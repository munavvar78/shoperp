using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using TrailFlow.Api.Endpoints;
using TrailFlow.Api.Middleware;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Add Clean Architecture Infrastructure
builder.Services.AddInfrastructure(builder.Configuration);

// Configure JWT Authentication (Fail-fast if secret key is missing or weak)
var jwtKey = builder.Configuration["Jwt:SecretKey"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
{
    throw new InvalidOperationException(
        "Jwt:SecretKey must be configured via appsettings or environment variables and be at least 32 characters long.");
}
var keyBytes = Encoding.UTF8.GetBytes(jwtKey);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
    options.SaveToken = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
        ValidateIssuer = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "TrailFlowRetailApi",
        ValidateAudience = true,
        ValidAudience = builder.Configuration["Jwt:Audience"] ?? "TrailFlowRetailMobile",
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30)
    };
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequireShopOwner", policy => policy.RequireRole("Owner"));
    options.AddPolicy("RequireManagerOrAbove", policy => policy.RequireRole("Owner", "Manager"));
    options.AddPolicy("RequireBillingAccess", policy => policy.RequireRole("Owner", "Manager", "Cashier"));
    options.AddPolicy("RequireInventoryAccess", policy => policy.RequireRole("Owner", "Manager", "InventoryManager"));
});

// Add Rate Limiting (Global + Strict Auth Brute-Force Limiter)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "global";
        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 100, // 100 requests per minute per IP
            Window = TimeSpan.FromMinutes(1),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 20
        });
    });

    options.AddPolicy("auth-strict", httpContext =>
    {
        var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "auth-global";
        return RateLimitPartition.GetFixedWindowLimiter($"auth:{partitionKey}", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10, // Max 10 auth attempts per minute per IP
            Window = TimeSpan.FromMinutes(1),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 0
        });
    });
});

// Configure CORS (Development allows local web clients; Production restricts to configured origins)
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("DevCors", policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());

    options.AddPolicy("ProdCors", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
        }
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "TrailFlow Retail Management API",
        Version = "v1",
        Description = "Production-grade retail billing and inventory management API for Indian shopkeepers."
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Enter 'Bearer' [space] and then your token.",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Centralized RFC 7807 Exception Handling
app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseCors("DevCors");
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseCors("ProdCors");
    app.UseHttpsRedirection();
}

// Serve uploaded product images from wwwroot/uploads
var webRootPath = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
Directory.CreateDirectory(Path.Combine(webRootPath, "uploads", "products"));
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(webRootPath)
});

// Security Headers Middleware
app.UseMiddleware<SecurityHeadersMiddleware>();

// Rate Limiter Middleware
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

// Map Health & Diagnostics (with real PostgreSQL connectivity check)
app.MapGet("/api/health", async (IApplicationDbContext dbContext) =>
{
    bool dbHealthy = false;
    try
    {
        dbHealthy = await dbContext.Database.CanConnectAsync();
    }
    catch
    {
        dbHealthy = false;
    }

    var payload = new
    {
        Status = dbHealthy ? "Healthy" : "Degraded",
        Service = "TrailFlow Retail API",
        Database = dbHealthy ? "Connected" : "Unreachable",
        TimestampUtc = DateTime.UtcNow
    };

    return dbHealthy
        ? Results.Ok(payload)
        : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
}).WithTags("Health");

// Map APK Download Endpoint (Authenticated & config-driven path)
app.MapGet("/download/apk", (IConfiguration configuration) =>
{
    var configuredPath = configuration["AppDistribution:ApkPath"];
    if (string.IsNullOrWhiteSpace(configuredPath) || !System.IO.File.Exists(configuredPath))
        return Results.NotFound(new { Error = "APK build not configured or unavailable." });

    return Results.File(configuredPath, "application/vnd.android.package-archive", "trailflow-app-release.apk");
}).WithTags("Download").RequireAuthorization();

// Map Feature Endpoints
app.MapAuthEndpoints();
app.MapShopEndpoints();
app.MapProductEndpoints();
app.MapBillingEndpoints();
app.MapCustomerEndpoints();
app.MapSupplierAndPurchaseEndpoints();
app.MapExpenseAndReportEndpoints();
app.MapSyncEndpoints();
app.MapStaffEndpoints();

app.Run();

public partial class Program { }
