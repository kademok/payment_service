using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PaymentService.Core.Enums;
using PaymentService.Core.Interfaces;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PaymentService.Infrastructure.Services.Providers;

public class PaystackPaymentProvider : IPaymentProvider
{
    private readonly ILogger<PaystackPaymentProvider> _logger;
    private readonly HttpClient _httpClient;
    private readonly string _secretKey;
    private readonly string _baseUrl = "https://api.paystack.co";

    public PaymentProvider ProviderName => PaymentProvider.Paystack;

    public PaystackPaymentProvider(
        IConfiguration configuration,
        ILogger<PaystackPaymentProvider> logger,
        IHttpClientFactory httpClientFactory)
    {
        _logger = logger;
        _httpClient = httpClientFactory.CreateClient();
        _secretKey = configuration["Paystack:SecretKey"] ?? throw new ArgumentNullException("Paystack:SecretKey");
        _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_secretKey}");
    }

    public async Task<InitiatePaymentResponse> InitiatePaymentAsync(
        InitiatePaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var payload = new
            {
                email = request.CustomerEmail,
                amount = (int)(request.Amount * 100), // Paystack uses kobo/cents
                currency = request.Currency,
                reference = request.Reference,
                callback_url = request.CallbackUrl,
                metadata = request.Metadata
            };

            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync($"{_baseUrl}/transaction/initialize", content, cancellationToken);
            var responseString = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<JsonDocument>(responseString);

            if (result?.RootElement.GetProperty("status").GetBoolean() == true)
            {
                var data = result.RootElement.GetProperty("data");
                return new InitiatePaymentResponse
                {
                    Success = true,
                    ExternalReference = data.GetProperty("reference").GetString(),
                    AuthorizationUrl = data.GetProperty("authorization_url").GetString(),
                    AccessCode = data.GetProperty("access_code").GetString()
                };
            }

            return new InitiatePaymentResponse
            {
                Success = false,
                ErrorMessage = result?.RootElement.GetProperty("message").GetString()
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Paystack payment initiation failed: {Reference}", request.Reference);
            return new InitiatePaymentResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    public async Task<VerifyPaymentResponse> VerifyPaymentAsync(
        string reference,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"{_baseUrl}/transaction/verify/{reference}", cancellationToken);
            var responseString = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<JsonDocument>(responseString);

            if (result?.RootElement.GetProperty("status").GetBoolean() == true)
            {
                var data = result.RootElement.GetProperty("data");
                var status = data.GetProperty("status").GetString();
                
                return new VerifyPaymentResponse
                {
                    Success = status == "success",
                    Status = status == "success" ? Core.Enums.PaymentStatus.Success : Core.Enums.PaymentStatus.Failed,
                    Amount = data.GetProperty("amount").GetDecimal() / 100m,
                    Currency = data.GetProperty("currency").GetString(),
                    Reference = data.GetProperty("reference").GetString(),
                    CardLast4 = data.TryGetProperty("authorization", out var auth) ? auth.GetProperty("last4").GetString() : null,
                    CardBrand = data.TryGetProperty("authorization", out var auth2) ? auth2.GetProperty("brand").GetString() : null,
                    PaidAt = data.TryGetProperty("paid_at", out var paidAt) ? DateTime.Parse(paidAt.GetString()!) : null
                };
            }

            return new VerifyPaymentResponse { Success = false, Status = Core.Enums.PaymentStatus.Failed };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Paystack verification failed: {Reference}", reference);
            return new VerifyPaymentResponse { Success = false, Status = Core.Enums.PaymentStatus.Failed, ErrorMessage = ex.Message };
        }
    }

    public async Task<RefundPaymentResponse> RefundPaymentAsync(
        RefundPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var payload = new
            {
                transaction = request.Reference,
                amount = request.Amount.HasValue ? (int)(request.Amount.Value * 100) : (int?)null
            };

            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync($"{_baseUrl}/refund", content, cancellationToken);
            var responseString = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<JsonDocument>(responseString);

            if (result?.RootElement.GetProperty("status").GetBoolean() == true)
            {
                return new RefundPaymentResponse
                {
                    Success = true,
                    Status = Core.Enums.RefundStatus.Success
                };
            }

            return new RefundPaymentResponse
            {
                Success = false,
                Status = Core.Enums.RefundStatus.Failed,
                ErrorMessage = result?.RootElement.GetProperty("message").GetString()
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Paystack refund failed: {Reference}", request.Reference);
            return new RefundPaymentResponse { Success = false, Status = Core.Enums.RefundStatus.Failed, ErrorMessage = ex.Message };
        }
    }

    public Task<bool> ValidateWebhookSignatureAsync(
        string payload,
        string signature,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var hash = ComputeHash(payload);
            return Task.FromResult(hash == signature);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Paystack webhook validation failed");
            return Task.FromResult(false);
        }
    }

    public async Task<VerifyPaymentResponse> ProcessWebhookAsync(
        string payload,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = JsonSerializer.Deserialize<JsonDocument>(payload);
            var eventType = result?.RootElement.GetProperty("event").GetString();

            if (eventType == "charge.success")
            {
                var data = result?.RootElement.GetProperty("data");
                var reference = data?.GetProperty("reference").GetString();
                
                if (!string.IsNullOrEmpty(reference))
                {
                    return await VerifyPaymentAsync(reference, cancellationToken);
                }
            }

            return new VerifyPaymentResponse { Success = false, Status = Core.Enums.PaymentStatus.Pending };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Paystack webhook processing failed");
            return new VerifyPaymentResponse { Success = false, Status = Core.Enums.PaymentStatus.Failed, ErrorMessage = ex.Message };
        }
    }

    private string ComputeHash(string message)
    {
        var keyBytes = Encoding.UTF8.GetBytes(_secretKey);
        var messageBytes = Encoding.UTF8.GetBytes(message);
        
        using var hmac = new HMACSHA512(keyBytes);
        var hashBytes = hmac.ComputeHash(messageBytes);
        return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
    }
}
