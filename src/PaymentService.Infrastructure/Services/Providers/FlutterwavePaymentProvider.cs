using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PaymentService.Core.Enums;
using PaymentService.Core.Interfaces;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PaymentService.Infrastructure.Services.Providers;

public class FlutterwavePaymentProvider : IPaymentProvider
{
    private readonly ILogger<FlutterwavePaymentProvider> _logger;
    private readonly HttpClient _httpClient;
    private readonly string _secretKey;
    private readonly string _publicKey;
    private readonly string _baseUrl = "https://api.flutterwave.com/v3";

    public PaymentProvider ProviderName => PaymentProvider.Flutterwave;

    public FlutterwavePaymentProvider(
        IConfiguration configuration,
        ILogger<FlutterwavePaymentProvider> logger,
        IHttpClientFactory httpClientFactory)
    {
        _logger = logger;
        _httpClient = httpClientFactory.CreateClient();
        _secretKey = configuration["Flutterwave:SecretKey"] ?? throw new ArgumentNullException("Flutterwave:SecretKey");
        _publicKey = configuration["Flutterwave:PublicKey"] ?? throw new ArgumentNullException("Flutterwave:PublicKey");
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
                tx_ref = request.Reference,
                amount = request.Amount,
                currency = request.Currency,
                redirect_url = request.RedirectUrl ?? "https://example.com/success",
                customer = new
                {
                    email = request.CustomerEmail,
                    phonenumber = request.CustomerPhone,
                    name = request.CustomerName
                },
                customizations = new
                {
                    title = "Payment",
                    description = "Payment for services"
                },
                meta = request.Metadata
            };

            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync($"{_baseUrl}/payments", content, cancellationToken);
            var responseString = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<JsonDocument>(responseString);

            if (result?.RootElement.GetProperty("status").GetString() == "success")
            {
                var data = result.RootElement.GetProperty("data");
                return new InitiatePaymentResponse
                {
                    Success = true,
                    ExternalReference = request.Reference,
                    AuthorizationUrl = data.GetProperty("link").GetString()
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
            _logger.LogError(ex, "Flutterwave payment initiation failed: {Reference}", request.Reference);
            return new InitiatePaymentResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    public async Task<VerifyPaymentResponse> VerifyPaymentAsync(
        string reference,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"{_baseUrl}/transactions/verify_by_reference?tx_ref={reference}", cancellationToken);
            var responseString = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<JsonDocument>(responseString);

            if (result?.RootElement.GetProperty("status").GetString() == "success")
            {
                var data = result.RootElement.GetProperty("data");
                var status = data.GetProperty("status").GetString();

                return new VerifyPaymentResponse
                {
                    Success = status == "successful",
                    Status = status == "successful" ? Core.Enums.PaymentStatus.Success : Core.Enums.PaymentStatus.Failed,
                    Amount = data.GetProperty("amount").GetDecimal(),
                    Currency = data.GetProperty("currency").GetString(),
                    Reference = data.GetProperty("tx_ref").GetString(),
                    CardLast4 = data.TryGetProperty("card", out var card) ? card.GetProperty("last_4digits").GetString() : null,
                    CardBrand = data.TryGetProperty("card", out var card2) ? card2.GetProperty("type").GetString() : null
                };
            }

            return new VerifyPaymentResponse { Success = false, Status = Core.Enums.PaymentStatus.Failed };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Flutterwave verification failed: {Reference}", reference);
            return new VerifyPaymentResponse { Success = false, Status = Core.Enums.PaymentStatus.Failed, ErrorMessage = ex.Message };
        }
    }

    public async Task<RefundPaymentResponse> RefundPaymentAsync(
        RefundPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // First get transaction ID from reference
            var verifyResponse = await VerifyPaymentAsync(request.Reference, cancellationToken);
            
            var payload = new
            {
                amount = request.Amount
            };

            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync($"{_baseUrl}/transactions/{request.Reference}/refund", content, cancellationToken);
            var responseString = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<JsonDocument>(responseString);

            if (result?.RootElement.GetProperty("status").GetString() == "success")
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
                Status = Core.Enums.RefundStatus.Failed
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Flutterwave refund failed: {Reference}", request.Reference);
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
            _logger.LogError(ex, "Flutterwave webhook validation failed");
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

            if (eventType == "charge.completed")
            {
                var data = result?.RootElement.GetProperty("data");
                var reference = data?.GetProperty("tx_ref").GetString();

                if (!string.IsNullOrEmpty(reference))
                {
                    return await VerifyPaymentAsync(reference, cancellationToken);
                }
            }

            return new VerifyPaymentResponse { Success = false, Status = Core.Enums.PaymentStatus.Pending };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Flutterwave webhook processing failed");
            return new VerifyPaymentResponse { Success = false, Status = Core.Enums.PaymentStatus.Failed, ErrorMessage = ex.Message };
        }
    }

    private string ComputeHash(string message)
    {
        using var sha256 = SHA256.Create();
        var hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(_secretKey + message));
        return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
    }
}
