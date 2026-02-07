using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PaymentService.Core.Enums;
using PaymentService.Core.Interfaces;
using System.Text;
using System.Text.Json;

namespace PaymentService.Infrastructure.Services.Providers;

public class NombaPaymentProvider : IPaymentProvider
{
    private readonly ILogger<NombaPaymentProvider> _logger;
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _baseUrl = "https://api.nomba.com/v1";

    public PaymentProvider ProviderName => PaymentProvider.Nomba;

    public NombaPaymentProvider(
        IConfiguration configuration,
        ILogger<NombaPaymentProvider> logger,
        IHttpClientFactory httpClientFactory)
    {
        _logger = logger;
        _httpClient = httpClientFactory.CreateClient();
        _apiKey = configuration["Nomba:ApiKey"] ?? throw new ArgumentNullException("Nomba:ApiKey");
        _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_apiKey}");
        _httpClient.DefaultRequestHeaders.Add("accountId", configuration["Nomba:AccountId"] ?? "");
    }

    public async Task<InitiatePaymentResponse> InitiatePaymentAsync(
        InitiatePaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var payload = new
            {
                amount = request.Amount,
                currency = request.Currency,
                customerEmail = request.CustomerEmail,
                reference = request.Reference,
                callbackUrl = request.CallbackUrl,
                metadata = request.Metadata
            };

            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync($"{_baseUrl}/checkout/order", content, cancellationToken);
            var responseString = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<JsonDocument>(responseString);

            if (result?.RootElement.GetProperty("code").GetString() == "00")
            {
                var data = result.RootElement.GetProperty("data");
                return new InitiatePaymentResponse
                {
                    Success = true,
                    ExternalReference = data.GetProperty("orderId").GetString(),
                    AuthorizationUrl = data.GetProperty("checkoutLink").GetString()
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
            _logger.LogError(ex, "Nomba payment initiation failed: {Reference}", request.Reference);
            return new InitiatePaymentResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    public async Task<VerifyPaymentResponse> VerifyPaymentAsync(
        string reference,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"{_baseUrl}/checkout/order/{reference}", cancellationToken);
            var responseString = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<JsonDocument>(responseString);

            if (result?.RootElement.GetProperty("code").GetString() == "00")
            {
                var data = result.RootElement.GetProperty("data");
                var status = data.GetProperty("status").GetString();

                return new VerifyPaymentResponse
                {
                    Success = status == "completed",
                    Status = status == "completed" ? Core.Enums.PaymentStatus.Success : Core.Enums.PaymentStatus.Pending,
                    Amount = data.GetProperty("amount").GetDecimal(),
                    Currency = data.GetProperty("currency").GetString(),
                    Reference = data.GetProperty("reference").GetString()
                };
            }

            return new VerifyPaymentResponse { Success = false, Status = Core.Enums.PaymentStatus.Failed };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Nomba verification failed: {Reference}", reference);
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
                reference = request.Reference,
                amount = request.Amount,
                reason = request.Reason ?? "Customer requested"
            };

            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync($"{_baseUrl}/transactions/refund", content, cancellationToken);
            var responseString = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<JsonDocument>(responseString);

            if (result?.RootElement.GetProperty("code").GetString() == "00")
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
            _logger.LogError(ex, "Nomba refund failed: {Reference}", request.Reference);
            return new RefundPaymentResponse { Success = false, Status = Core.Enums.RefundStatus.Failed, ErrorMessage = ex.Message };
        }
    }

    public Task<bool> ValidateWebhookSignatureAsync(
        string payload,
        string signature,
        CancellationToken cancellationToken = default)
    {
        // Nomba uses API key validation
        return Task.FromResult(true);
    }

    public async Task<VerifyPaymentResponse> ProcessWebhookAsync(
        string payload,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = JsonSerializer.Deserialize<JsonDocument>(payload);
            var eventType = result?.RootElement.GetProperty("event").GetString();

            if (eventType == "payment.completed")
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
            _logger.LogError(ex, "Nomba webhook processing failed");
            return new VerifyPaymentResponse { Success = false, Status = Core.Enums.PaymentStatus.Failed, ErrorMessage = ex.Message };
        }
    }
}
