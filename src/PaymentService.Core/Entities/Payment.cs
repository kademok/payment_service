using PaymentService.Core.Common;
using PaymentService.Core.Enums;

namespace PaymentService.Core.Entities;

public class Payment : BaseEntity
{
    public string Reference { get; set; } = string.Empty; // Our internal reference
    public string? ExternalReference { get; set; } // Provider's reference
    
    public PaymentProvider Provider { get; set; }
    public PaymentStatus Status { get; set; }
    public PaymentMethod Method { get; set; }
    public TransactionType TransactionType { get; set; }
    
    public string CustomerId { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
    public string? CustomerName { get; set; }
    
    public decimal Amount { get; set; }
    public Currency Currency { get; set; }
    public decimal Fee { get; set; }
    public decimal NetAmount { get; set; } // Amount - Fee
    
    public string? Description { get; set; }
    public string? Metadata { get; set; } // JSON string for additional data
    
    public string? CallbackUrl { get; set; }
    public string? RedirectUrl { get; set; }
    public string? AuthorizationUrl { get; set; } // For customer to complete payment
    
    public string? CardLast4 { get; set; }
    public string? CardBrand { get; set; }
    public string? CardBank { get; set; }
    public string? AccountNumber { get; set; }
    public string? AccountName { get; set; }
    
    public string? ErrorMessage { get; set; }
    public string? ProviderResponse { get; set; } // Raw response from provider
    
    public DateTime? AuthorizedAt { get; set; }
    public DateTime? CapturedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    
    public int RetryCount { get; set; }
    public int MaxRetries { get; set; } = 3;
    
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    
    // For split payments
    public Guid? ParentPaymentId { get; set; }
    public bool IsSplitPayment { get; set; }
    
    // Navigation properties
    public Payment? ParentPayment { get; set; }
    public ICollection<Payment> SplitPayments { get; set; } = new List<Payment>();
    public ICollection<PaymentAttempt> Attempts { get; set; } = new List<PaymentAttempt>();
    public ICollection<Refund> Refunds { get; set; } = new List<Refund>();
    public ICollection<WebhookLog> WebhookLogs { get; set; } = new List<WebhookLog>();
}
