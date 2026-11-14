using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TrailFlow.Application.Common.Interfaces;
using TrailFlow.Infrastructure.Persistence;
using TrailFlow.Infrastructure.Services;

namespace TrailFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection") 
            ?? "Host=localhost;Port=5432;Database=trailflow_db;Username=trailflow;Password=trailflow_secret";

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString, b => b.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName)));

        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<ICurrentTenantService, CurrentTenantService>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddScoped<ISmsProvider, MockSmsProvider>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddSingleton<TrailFlow.Application.Services.IGstCalculationService, TrailFlow.Application.Services.GstCalculationService>();
        services.AddHttpContextAccessor();

        return services;
    }
}

