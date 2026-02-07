using PaymentService.Core.Common;
using PaymentService.Core.Enums;

namespace PaymentService.Core.Entities;

public class Refund : BaseEntity
{
    public Guid PaymentId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string? ExternalReference { get; set; }
    
    public RefundStatus Status { get; set; }
    public decimal Amount { get; set; }
    public Currency Currency { get; set; }
    
    public string Reason { get; set; } = string.Empty;
    public string? Metadata { get; set; }
    
    public string? ErrorMessage { get; set; }
    public string? ProviderResponse { get; set; }
    
    public DateTime? CompletedAt { get; set; }
    
    public string InitiatedBy { get; set; } = string.Empty;
    
    // Navigation properties
    public Payment Payment { get; set; } = null!;
}
