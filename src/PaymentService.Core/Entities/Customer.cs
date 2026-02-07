using PaymentService.Core.Common;

namespace PaymentService.Core.Entities;

public class Customer : BaseEntity
{
    public string CustomerId { get; set; } = string.Empty; // External customer ID
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    
    public string? StripeCustomerId { get; set; }
    public string? PaystackCustomerId { get; set; }
    public string? FlutterwaveCustomerId { get; set; }
    public string? NombaCustomerId { get; set; }
    
    public string? Metadata { get; set; }
    
    // Navigation properties
    public ICollection<SavedPaymentMethod> SavedPaymentMethods { get; set; } = new List<SavedPaymentMethod>();
}
