using PaymentService.Core.Common;
using PaymentService.Core.Enums;

namespace PaymentService.Core.Entities;

public class SavedPaymentMethod : BaseEntity
{
    public Guid CustomerId { get; set; }
    public PaymentProvider Provider { get; set; }
    public PaymentMethod Method { get; set; }
    
    public string? CardLast4 { get; set; }
    public string? CardBrand { get; set; }
    public string? CardExpMonth { get; set; }
    public string? CardExpYear { get; set; }
    
    public string? AccountNumber { get; set; }
    public string? AccountName { get; set; }
    public string? BankName { get; set; }
    public string? BankCode { get; set; }
    
    public string? Token { get; set; } // Provider's token
    public string? AuthorizationCode { get; set; } // For Paystack
    
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    
    // Navigation properties
    public Customer Customer { get; set; } = null!;
}
