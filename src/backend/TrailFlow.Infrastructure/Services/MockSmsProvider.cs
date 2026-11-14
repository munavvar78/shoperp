using Microsoft.Extensions.Logging;
using TrailFlow.Application.Common.Interfaces;

namespace TrailFlow.Infrastructure.Services;

public class MockSmsProvider : ISmsProvider
{
    private readonly ILogger<MockSmsProvider> _logger;

    public MockSmsProvider(ILogger<MockSmsProvider> logger)
    {
        _logger = logger;
    }

    public Task<bool> SendOtpAsync(string phoneNumber, string otpCode, CancellationToken cancellationToken = default)
    {
        // In local/test/mock mode: Log securely without exposing to third parties
        _logger.LogInformation("[MOCK SMS] Sent OTP '{OtpCode}' to mobile '{PhoneNumber}'", otpCode, phoneNumber);
        return Task.FromResult(true);
    }
}

