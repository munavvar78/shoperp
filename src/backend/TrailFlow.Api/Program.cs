using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using TrailFlow.Api.Endpoints;
using TrailFlow.Api.Middleware;
using TrailFlow.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Add Clean Architecture Infrastructure
builder.Services.AddInfrastructure(builder.Configuration);

// Configure JWT Authentication
var jwtKey = builder.Configuration["Jwt:SecretKey"] ?? "TrailFlow_Production_Grade_Super_Secret_Key_For_Jwt_Auth_2026_Minimum_32_Chars!";
var keyBytes = Encoding.UTF8.GetBytes(jwtKey);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false; // Set true in strict TLS production
    options.SaveToken = true;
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

// Add Rate Limiting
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

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Security Headers Middleware
app.UseMiddleware<SecurityHeadersMiddleware>();

// Rate Limiter Middleware
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

// Map Health & Diagnostics
app.MapGet("/api/health", () => Results.Ok(new
{
    Status = "Healthy",
    Service = "TrailFlow Retail API",
    TimestampUtc = DateTime.UtcNow
})).WithTags("Health");

// Map Feature Endpoints
app.MapAuthEndpoints();
app.MapProductEndpoints();
app.MapBillingEndpoints();
app.MapCustomerEndpoints();
app.MapSupplierAndPurchaseEndpoints();
app.MapExpenseAndReportEndpoints();
app.MapSyncEndpoints();
app.MapStaffEndpoints();

app.Run();

public partial class Program { }
