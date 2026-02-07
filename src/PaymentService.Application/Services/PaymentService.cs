using Microsoft.Extensions.Logging;
using PaymentService.Application.DTOs;
using PaymentService.Core.Entities;
using PaymentService.Core.Enums;
using PaymentService.Core.Interfaces;

namespace PaymentService.Application.Services;

public interface IPaymentService
{
    Task<PaymentResponseDto> InitiatePaymentAsync(InitiatePaymentDto dto, CancellationToken cancellationToken = default);
    Task<PaymentResponseDto> VerifyPaymentAsync(string reference, CancellationToken cancellationToken = default);
    Task<PaymentResponseDto> RefundPaymentAsync(RefundPaymentDto dto, CancellationToken cancellationToken = default);
    Task<Payment?> GetPaymentAsync(string reference, CancellationToken cancellationToken = default);
    Task<List<Payment>> GetCustomerPaymentsAsync(string customerEmail, CancellationToken cancellationToken = default);
}

public class PaymentService : IPaymentService
{
    private readonly ILogger<PaymentService> _logger;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IEnumerable<IPaymentProvider> _providers;
    private readonly IMessageQueue _messageQueue;

    public PaymentService(
        ILogger<PaymentService> logger,
        IUnitOfWork unitOfWork,
        IEnumerable<IPaymentProvider> providers,
        IMessageQueue messageQueue)
    {
        _logger = logger;
        _unitOfWork = unitOfWork;
        _providers = providers;
        _messageQueue = messageQueue;
    }

    public async Task<PaymentResponseDto> InitiatePaymentAsync(
        InitiatePaymentDto dto,
        CancellationToken cancellationToken = default)
    {
        var provider = _providers.FirstOrDefault(p => p.ProviderName == dto.Provider);
        if (provider == null)
        {
            throw new ArgumentException($"Payment provider {dto.Provider} not configured");
        }

        var reference = GenerateReference();
        
        // Create payment record
        var payment = new Payment
        {
            Reference = reference,
            Amount = dto.Amount,
            Currency = dto.Currency,
            Provider = dto.Provider,
            Method = dto.Method,
            Status = PaymentStatus.Pending,
            CustomerEmail = dto.CustomerEmail,
            CustomerPhone = dto.CustomerPhone,
            CustomerName = dto.CustomerName,
            Metadata = dto.Metadata != null ? System.Text.Json.JsonSerializer.Serialize(dto.Metadata) : null
        };

        await _unitOfWork.Repository<Payment>().AddAsync(payment, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        try
        {
            // Initiate with provider
            var request = new InitiatePaymentRequest
            {
                Reference = reference,
                Amount = dto.Amount,
                Currency = dto.Currency,
                CustomerEmail = dto.CustomerEmail,
                CustomerPhone = dto.CustomerPhone,
                CustomerName = dto.CustomerName,
                RedirectUrl = dto.RedirectUrl,
                CallbackUrl = dto.CallbackUrl,
                Metadata = dto.Metadata
            };

            var response = await provider.InitiatePaymentAsync(request, cancellationToken);

            // Record attempt
            var attempt = new PaymentAttempt
            {
                PaymentId = payment.Id,
                AttemptNumber = 1,
                Status = response.Success ? PaymentStatus.Pending : PaymentStatus.Failed,
                ErrorMessage = response.ErrorMessage
            };

            await _unitOfWork.Repository<PaymentAttempt>().AddAsync(attempt, cancellationToken);

            if (response.Success)
            {
                payment.ExternalReference = response.ExternalReference;
                payment.AuthorizationUrl = response.AuthorizationUrl;
                await _unitOfWork.CommitAsync(cancellationToken);

                // Queue for processing
                await _messageQueue.PublishAsync("payment.initiated", new
                {
                    PaymentId = payment.Id,
                    Reference = reference,
                    Provider = dto.Provider.ToString()
                }, cancellationToken);
            }
            else
            {
                payment.Status = PaymentStatus.Failed;
                await _unitOfWork.CommitAsync(cancellationToken);
            }

            return new PaymentResponseDto
            {
                Reference = reference,
                AuthorizationUrl = response.AuthorizationUrl,
                Status = payment.Status,
                Amount = payment.Amount,
                Currency = payment.Currency,
                Provider = payment.Provider
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Payment initiation failed: {Reference}", reference);
            payment.Status = PaymentStatus.Failed;
            await _unitOfWork.CommitAsync(cancellationToken);
            throw;
        }
    }

    public async Task<PaymentResponseDto> VerifyPaymentAsync(
        string reference,
        CancellationToken cancellationToken = default)
    {
        var payment = await _unitOfWork.Repository<Payment>()
            .FirstOrDefaultAsync(p => p.Reference == reference, cancellationToken);

        if (payment == null)
        {
            throw new ArgumentException($"Payment {reference} not found");
        }

        var provider = _providers.FirstOrDefault(p => p.ProviderName == payment.Provider);
        if (provider == null)
        {
            throw new ArgumentException($"Payment provider {payment.Provider} not configured");
        }

        var response = await provider.VerifyPaymentAsync(reference, cancellationToken);
        
        if (response.Success)
        {
            payment.Status = response.Status;
            payment.PaidAt = response.Status == PaymentStatus.Success ? DateTime.UtcNow : null;
            payment.CardLast4 = response.CardLast4;
            payment.CardBrand = response.CardBrand;
            payment.UpdatedAt = DateTime.UtcNow;
            
            await _unitOfWork.CommitAsync(cancellationToken);
        }

        return new PaymentResponseDto
        {
            Reference = payment.Reference,
            Status = payment.Status,
            Amount = payment.Amount,
            Currency = payment.Currency,
            Provider = payment.Provider
        };
    }

    public async Task<PaymentResponseDto> RefundPaymentAsync(
        RefundPaymentDto dto,
        CancellationToken cancellationToken = default)
    {
        var payment = await _unitOfWork.Repository<Payment>()
            .FirstOrDefaultAsync(p => p.Reference == dto.Reference, cancellationToken);

        if (payment == null)
        {
            throw new ArgumentException($"Payment {dto.Reference} not found");
        }

        if (payment.Status != PaymentStatus.Success)
        {
            throw new InvalidOperationException("Cannot refund a payment that is not successful");
        }

        var provider = _providers.FirstOrDefault(p => p.ProviderName == payment.Provider);
        if (provider == null)
        {
            throw new ArgumentException($"Payment provider {payment.Provider} not configured");
        }

        var refundAmount = dto.Amount ?? payment.Amount;
        
        if (refundAmount > payment.Amount)
        {
            throw new ArgumentException("Refund amount cannot exceed payment amount");
        }

        var request = new RefundPaymentRequest
        {
            Reference = dto.Reference,
            Amount = refundAmount,
            Reason = dto.Reason
        };

        var response = await provider.RefundPaymentAsync(request, cancellationToken);

        // Create refund record
        var refund = new Refund
        {
            PaymentId = payment.Id,
            Amount = refundAmount,
            Status = response.Status,
            Reason = dto.Reason
        };

        await _unitOfWork.Repository<Refund>().AddAsync(refund, cancellationToken);

        if (response.Success)
        {
            payment.Status = PaymentStatus.Refunded;
            payment.UpdatedAt = DateTime.UtcNow;
        }

        await _unitOfWork.CommitAsync(cancellationToken);

        return new PaymentResponseDto
        {
            Reference = payment.Reference,
            Status = payment.Status,
            Amount = payment.Amount,
            Currency = payment.Currency,
            Provider = payment.Provider
        };
    }

    public async Task<Payment?> GetPaymentAsync(
        string reference,
        CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.Repository<Payment>()
            .FirstOrDefaultAsync(p => p.Reference == reference, cancellationToken);
    }

    public async Task<List<Payment>> GetCustomerPaymentsAsync(
        string customerEmail,
        CancellationToken cancellationToken = default)
    {
        return (await _unitOfWork.Repository<Payment>()
            .FindAsync(p => p.CustomerEmail == customerEmail, cancellationToken))
            .OrderByDescending(p => p.CreatedAt)
            .ToList();
    }

    private static string GenerateReference()
    {
        return $"PAY_{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid():N}".Substring(0, 50);
    }
}
