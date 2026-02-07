namespace PaymentService.Core.Enums;

public enum PaymentStatus
{
    Pending = 1,
    Processing = 2,
    Authorized = 3,
    Captured = 4,
    Success = 5,
    Failed = 6,
    Cancelled = 7,
    Refunded = 8,
    PartiallyRefunded = 9,
    Expired = 10,
    RequiresAction = 11  // For 3DS, OTP, etc.
}
