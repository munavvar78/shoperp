using Npgsql;

namespace TrailFlow.Infrastructure;

/// <summary>
/// Resolves PostgreSQL connection strings from either ASP.NET Core ConnectionStrings:DefaultConnection
/// or standard cloud PaaS DATABASE_URL URIs (Railway, Render, Neon, Supabase, Heroku).
/// </summary>
public static class DatabaseConnectionStringResolver
{
    public const string LocalFallback =
        "Host=localhost;Port=5432;Database=trailflow_db;Username=trailflow;Password=trailflow_secret";

    public static string Resolve(string? configuredConnectionString, string? databaseUrl)
    {
        // Prefer DATABASE_URL if it is set and looks like a real value (cloud PaaS platforms inject this)
        if (!string.IsNullOrWhiteSpace(databaseUrl))
        {
            return Normalize(databaseUrl);
        }

        if (!string.IsNullOrWhiteSpace(configuredConnectionString))
        {
            return Normalize(configuredConnectionString);
        }

        return LocalFallback;
    }

    public static string Normalize(string raw)
    {
        var trimmed = raw.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        var uri = new Uri(trimmed);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = uri.AbsolutePath.TrimStart('/')
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var userInfoParts = uri.UserInfo.Split(':', 2);
            builder.Username = Uri.UnescapeDataString(userInfoParts[0]);
            if (userInfoParts.Length > 1)
            {
                builder.Password = Uri.UnescapeDataString(userInfoParts[1]);
            }
        }

        if (!string.IsNullOrWhiteSpace(uri.Query))
        {
            var query = uri.Query.TrimStart('?');
            foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = pair.Split('=', 2);
                var key = Uri.UnescapeDataString(kv[0]).Trim().ToLowerInvariant();
                var value = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]).Trim() : string.Empty;

                if (key == "sslmode" && Enum.TryParse<SslMode>(value, ignoreCase: true, out var sslMode))
                {
                    builder.SslMode = sslMode;
                }
            }
        }

        return builder.ConnectionString;
    }
}

