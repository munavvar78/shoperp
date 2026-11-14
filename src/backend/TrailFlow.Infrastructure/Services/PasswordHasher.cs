using TrailFlow.Application.Common.Interfaces;

namespace TrailFlow.Infrastructure.Services;

public class PasswordHasher : IPasswordHasher
{
    public string HashPassword(string password)
    {
        return BCrypt.Net.BCrypt.EnhancedHashPassword(password, workFactor: 11);
    }

    public bool VerifyPassword(string password, string hash)
    {
        if (string.IsNullOrEmpty(hash) || string.IsNullOrEmpty(password))
            return false;

        return BCrypt.Net.BCrypt.EnhancedVerify(password, hash);
    }
}

