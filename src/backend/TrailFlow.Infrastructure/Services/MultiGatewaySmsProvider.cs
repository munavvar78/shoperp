using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TrailFlow.Application.Common.Interfaces;

namespace TrailFlow.Infrastructure.Services;

public class MultiGatewaySmsProvider : ISmsProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MultiGatewaySmsProvider> _logger;

    public MultiGatewaySmsProvider(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<MultiGatewaySmsProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<bool> SendOtpAsync(string phoneNumber, string otpCode, CancellationToken cancellationToken = default)
    {
        var cleanPhone = new string(phoneNumber.Where(char.IsDigit).ToArray());
        if (cleanPhone.Length > 10 && cleanPhone.StartsWith("91"))
        {
            cleanPhone = cleanPhone.Substring(2);
        }

        var provider = _configuration["SmsSettings:Provider"] ?? "Mock";
        var client = _httpClientFactory.CreateClient("SmsClient");

        try
        {
            switch (provider.ToLowerInvariant())
            {
                case "fast2sms":
                {
                    var apiKey = _configuration["SmsSettings:Fast2Sms:ApiKey"];
                    if (string.IsNullOrWhiteSpace(apiKey))
                    {
                        _logger.LogWarning("[FAST2SMS] ApiKey not configured. Please add your Fast2SMS key in appsettings.json.");
                        break;
                    }

                    var request = new HttpRequestMessage(HttpMethod.Post, "https://www.fast2sms.com/dev/bulkV2");
                    request.Headers.Add("authorization", apiKey);
                    var payload = new
                    {
                        variables_values = otpCode,
                        route = "otp",
                        numbers = cleanPhone
                    };
                    request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

                    var response = await client.SendAsync(request, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    if (response.IsSuccessStatusCode)
                    {
                        _logger.LogInformation("[FAST2SMS] Real OTP SMS sent successfully to {Phone}: {Body}", cleanPhone, body);
                        return true;
                    }

                    _logger.LogError("[FAST2SMS] Failed sending SMS: {StatusCode} {Body}", response.StatusCode, body);
                    break;
                }

                case "twofactor":
                case "2factor":
                {
                    var apiKey = _configuration["SmsSettings:TwoFactor:ApiKey"];
                    if (string.IsNullOrWhiteSpace(apiKey))
                    {
                        _logger.LogWarning("[2FACTOR] ApiKey not configured. Please add your 2Factor key in appsettings.json.");
                        break;
                    }

                    var url = $"https://2factor.in/API/V1/{apiKey}/SMS/{cleanPhone}/{otpCode}/OTP1";
                    var response = await client.GetAsync(url, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    if (response.IsSuccessStatusCode)
                    {
                        _logger.LogInformation("[2FACTOR] Real OTP SMS sent to {Phone}: {Body}", cleanPhone, body);
                        return true;
                    }
                    _logger.LogError("[2FACTOR] Failed sending SMS: {StatusCode} {Body}", response.StatusCode, body);
                    break;
                }

                case "twilio":
                {
                    var accountSid = _configuration["SmsSettings:Twilio:AccountSid"];
                    var authToken = _configuration["SmsSettings:Twilio:AuthToken"];
                    var fromNumber = _configuration["SmsSettings:Twilio:FromNumber"];

                    if (string.IsNullOrWhiteSpace(accountSid) || string.IsNullOrWhiteSpace(authToken))
                    {
                        _logger.LogWarning("[TWILIO] Credentials not configured.");
                        break;
                    }

                    var url = $"https://api.twilio.com/2010-04-01/Accounts/{accountSid}/Messages.json";
                    var request = new HttpRequestMessage(HttpMethod.Post, url);
                    var credentials = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{accountSid}:{authToken}"));
                    request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

                    var form = new Dictionary<string, string>
                    {
                        { "To", $"+91{cleanPhone}" },
                        { "From", fromNumber ?? "" },
                        { "Body", $"Your TrailFlow verification code is: {otpCode}. Valid for 5 minutes." }
                    };
                    request.Content = new FormUrlEncodedContent(form);

                    var response = await client.SendAsync(request, cancellationToken);
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    if (response.IsSuccessStatusCode)
                    {
                        _logger.LogInformation("[TWILIO] Real OTP SMS sent to +91{Phone}", cleanPhone);
                        return true;
                    }
                    _logger.LogError("[TWILIO] Failed sending SMS: {StatusCode} {Body}", response.StatusCode, body);
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception while sending real SMS OTP to {Phone}", cleanPhone);
        }

        var allowDevOtpLog = string.Equals(_configuration["Auth:EnableDevOtpBypass"], "true", StringComparison.OrdinalIgnoreCase);
        if (allowDevOtpLog)
        {
            _logger.LogInformation("[DEV OTP SERVICE] Real SMS gateway not active. Verification Code for +91 {Phone} is: {OtpCode}", cleanPhone, otpCode);
        }
        else
        {
            _logger.LogInformation("[OTP SERVICE] SMS gateway '{Provider}' fallback triggered for +91 {Phone}. OTP redacted.", provider, cleanPhone);
        }
        return true;
    }
}

