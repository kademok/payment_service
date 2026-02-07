using PaymentService.Core.Common;
using PaymentService.Core.Enums;

namespace PaymentService.Core.Entities;

public class PaymentAttempt : BaseEntity
{
    public Guid PaymentId { get; set; }
    public PaymentStatus Status { get; set; }
    
    public string? ExternalReference { get; set; }
    public string? Response { get; set; }
    public string? ErrorMessage { get; set; }
    
    public DateTime AttemptedAt { get; set; }
    public int AttemptNumber { get; set; }
    
    public string? IpAddress { get; set; }
    
    // Navigation properties
    public Payment Payment { get; set; } = null!;
}
