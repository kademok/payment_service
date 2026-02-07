using PaymentService.Core.Entities;
using PaymentService.Core.Enums;

namespace PaymentService.Application.DTOs;

public class InitiatePaymentDto
{
    public decimal Amount { get; set; }
    public string Currency { get; set; } = null!;
    public PaymentProvider Provider { get; set; }
    public PaymentMethod Method { get; set; }
    public string CustomerEmail { get; set; } = null!;
    public string? CustomerPhone { get; set; }
    public string? CustomerName { get; set; }
    public string? RedirectUrl { get; set; }
    public string? CallbackUrl { get; set; }
    public Dictionary<string, string>? Metadata { get; set; }
}

public class PaymentResponseDto
{
    public string Reference { get; set; } = null!;
    public string? AuthorizationUrl { get; set; }
    public PaymentStatus Status { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = null!;
    public PaymentProvider Provider { get; set; }
}

public class VerifyPaymentDto
{
    public string Reference { get; set; } = null!;
}

public class RefundPaymentDto
{
    public string Reference { get; set; } = null!;
    public decimal? Amount { get; set; }
    public string? Reason { get; set; }
}

public class WebhookDto
{
    public PaymentProvider Provider { get; set; }
    public string Payload { get; set; } = null!;
    public string Signature { get; set; } = null!;
}
