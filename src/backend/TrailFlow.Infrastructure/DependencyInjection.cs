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
        var connectionString = DatabaseConnectionStringResolver.Resolve(
            configuration.GetConnectionString("DefaultConnection"),
            configuration["DATABASE_URL"] ?? Environment.GetEnvironmentVariable("DATABASE_URL"));

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString, b => b.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName)));

        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<ICurrentTenantService, CurrentTenantService>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddHttpClient();
        services.AddScoped<ISmsProvider, MultiGatewaySmsProvider>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddSingleton<TrailFlow.Application.Services.IGstCalculationService, TrailFlow.Application.Services.GstCalculationService>();
        services.AddHttpContextAccessor();

        return services;
    }
}

