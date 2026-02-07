using PaymentService.Core.Enums;

namespace PaymentService.Core.Interfaces;

public class InitiatePaymentRequest
{
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
    public string? CustomerName { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string? CallbackUrl { get; set; }
    public string? RedirectUrl { get; set; }
    public Dictionary<string, object>? Metadata { get; set; }
    public PaymentMethod? PaymentMethod { get; set; }
}

public class InitiatePaymentResponse
{
    public bool Success { get; set; }
    public string? ExternalReference { get; set; }
    public string? AuthorizationUrl { get; set; }
    public string? AccessCode { get; set; }
    public string? ErrorMessage { get; set; }
    public Dictionary<string, object>? AdditionalData { get; set; }
}

public class VerifyPaymentResponse
{
    public bool Success { get; set; }
    public PaymentStatus Status { get; set; }
    public decimal Amount { get; set; }
    public string? Currency { get; set; }
    public string? Reference { get; set; }
    public string? CardLast4 { get; set; }
    public string? CardBrand { get; set; }
    public string? CardBank { get; set; }
    public string? ErrorMessage { get; set; }
    public Dictionary<string, object>? AdditionalData { get; set; }
    public DateTime? PaidAt { get; set; }
}

public class RefundPaymentRequest
{
    public string Reference { get; set; } = string.Empty;
    public decimal? Amount { get; set; } // Null for full refund
    public string? Reason { get; set; }
}

public class RefundPaymentResponse
{
    public bool Success { get; set; }
    public string? RefundReference { get; set; }
    public RefundStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public Dictionary<string, object>? AdditionalData { get; set; }
}

public interface IPaymentProvider
{
    PaymentProvider ProviderName { get; }
    
    Task<InitiatePaymentResponse> InitiatePaymentAsync(
        InitiatePaymentRequest request, 
        CancellationToken cancellationToken = default);
    
    Task<VerifyPaymentResponse> VerifyPaymentAsync(
        string reference, 
        CancellationToken cancellationToken = default);
    
    Task<RefundPaymentResponse> RefundPaymentAsync(
        RefundPaymentRequest request, 
        CancellationToken cancellationToken = default);
    
    Task<bool> ValidateWebhookSignatureAsync(
        string payload, 
        string signature, 
        CancellationToken cancellationToken = default);
    
    Task<VerifyPaymentResponse> ProcessWebhookAsync(
        string payload, 
        CancellationToken cancellationToken = default);
}
