using PaymentService.Core.Common;
using PaymentService.Core.Enums;

namespace PaymentService.Core.Entities;

public class WebhookLog : BaseEntity
{
    public Guid? PaymentId { get; set; }
    public PaymentProvider Provider { get; set; }
    
    public string Event { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    
    public bool IsProcessed { get; set; }
    public string? ProcessingError { get; set; }
    public DateTime? ProcessedAt { get; set; }
    
    public string? Signature { get; set; }
    public bool IsVerified { get; set; }
    
    // Navigation properties
    public Payment? Payment { get; set; }
}
