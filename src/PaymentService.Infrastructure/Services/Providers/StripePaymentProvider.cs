using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PaymentService.Core.Enums;
using PaymentService.Core.Interfaces;
using Stripe;
using Stripe.Checkout;
using System.Text.Json;

namespace PaymentService.Infrastructure.Services.Providers;

public class StripePaymentProvider : IPaymentProvider
{
    private readonly ILogger<StripePaymentProvider> _logger;
    private readonly string _secretKey;
    private readonly string _webhookSecret;

    public PaymentProvider ProviderName => PaymentProvider.Stripe;

    public StripePaymentProvider(
        IConfiguration configuration,
        ILogger<StripePaymentProvider> logger)
    {
        _logger = logger;
        _secretKey = configuration["Stripe:SecretKey"] ?? throw new ArgumentNullException("Stripe:SecretKey");
        _webhookSecret = configuration["Stripe:WebhookSecret"] ?? string.Empty;
        
        StripeConfiguration.ApiKey = _secretKey;
    }

    public async Task<InitiatePaymentResponse> InitiatePaymentAsync(
        InitiatePaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var options = new SessionCreateOptions
            {
                PaymentMethodTypes = new List<string> { "card" },
                LineItems = new List<SessionLineItemOptions>
                {
                    new SessionLineItemOptions
                    {
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            Currency = request.Currency.ToLower(),
                            ProductData = new SessionLineItemPriceDataProductDataOptions
                            {
                                Name = "Payment",
                            },
                            UnitAmount = (long)(request.Amount * 100), // Stripe uses cents
                        },
                        Quantity = 1,
                    },
                },
                Mode = "payment",
                SuccessUrl = request.RedirectUrl ?? "https://example.com/success",
                CancelUrl = "https://example.com/cancel",
                ClientReferenceId = request.Reference,
                CustomerEmail = request.CustomerEmail,
                Metadata = request.Metadata?.ToDictionary(k => k.Key, v => v.Value.ToString()) ?? new Dictionary<string, string>()
            };

            var service = new SessionService();
            var session = await service.CreateAsync(options, cancellationToken: cancellationToken);

            _logger.LogInformation("Stripe payment initiated: {Reference}", request.Reference);

            return new InitiatePaymentResponse
            {
                Success = true,
                ExternalReference = session.Id,
                AuthorizationUrl = session.Url,
                AdditionalData = new Dictionary<string, object>
                {
                    { "sessionId", session.Id },
                    { "paymentIntentId", session.PaymentIntentId ?? string.Empty }
                }
            };
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex, "Stripe payment initiation failed: {Reference}", request.Reference);
            return new InitiatePaymentResponse
            {
                Success = false,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<VerifyPaymentResponse> VerifyPaymentAsync(
        string reference,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var service = new SessionService();
            var session = await service.GetAsync(reference, cancellationToken: cancellationToken);

            var status = session.PaymentStatus switch
            {
                "paid" => Core.Enums.PaymentStatus.Success,
                "unpaid" => Core.Enums.PaymentStatus.Pending,
                _ => Core.Enums.PaymentStatus.Failed
            };

            return new VerifyPaymentResponse
            {
                Success = session.PaymentStatus == "paid",
                Status = status,
                Amount = session.AmountTotal.HasValue ? session.AmountTotal.Value / 100m : 0,
                Currency = session.Currency?.ToUpper(),
                Reference = session.ClientReferenceId,
                PaidAt = session.PaymentStatus == "paid" ? DateTime.UtcNow : null
            };
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex, "Stripe payment verification failed: {Reference}", reference);
            return new VerifyPaymentResponse
            {
                Success = false,
                Status = Core.Enums.PaymentStatus.Failed,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<RefundPaymentResponse> RefundPaymentAsync(
        RefundPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // First get the session to find the payment intent
            var sessionService = new SessionService();
            var session = await sessionService.GetAsync(request.Reference, cancellationToken: cancellationToken);

            if (string.IsNullOrEmpty(session.PaymentIntentId))
            {
                return new RefundPaymentResponse
                {
                    Success = false,
                    Status = Core.Enums.RefundStatus.Failed,
                    ErrorMessage = "Payment intent not found"
                };
            }

            var options = new RefundCreateOptions
            {
                PaymentIntent = session.PaymentIntentId,
                Amount = request.Amount.HasValue ? (long)(request.Amount.Value * 100) : null,
                Reason = string.IsNullOrEmpty(request.Reason) ? "requested_by_customer" : "requested_by_customer",
                Metadata = new Dictionary<string, string>
                {
                    { "reason", request.Reason ?? "Customer requested" }
                }
            };

            var service = new RefundService();
            var refund = await service.CreateAsync(options, cancellationToken: cancellationToken);

            return new RefundPaymentResponse
            {
                Success = refund.Status == "succeeded",
                RefundReference = refund.Id,
                Status = refund.Status == "succeeded" ? Core.Enums.RefundStatus.Success : Core.Enums.RefundStatus.Pending
            };
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex, "Stripe refund failed: {Reference}", request.Reference);
            return new RefundPaymentResponse
            {
                Success = false,
                Status = Core.Enums.RefundStatus.Failed,
                ErrorMessage = ex.Message
            };
        }
    }

    public Task<bool> ValidateWebhookSignatureAsync(
        string payload,
        string signature,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var stripeEvent = EventUtility.ConstructEvent(
                payload,
                signature,
                _webhookSecret
            );

            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Stripe webhook signature validation failed");
            return Task.FromResult(false);
        }
    }

    public async Task<VerifyPaymentResponse> ProcessWebhookAsync(
        string payload,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var stripeEvent = EventUtility.ParseEvent(payload);

            if (stripeEvent.Type == Events.CheckoutSessionCompleted)
            {
                var session = stripeEvent.Data.Object as Session;
                if (session != null)
                {
                    return await VerifyPaymentAsync(session.Id, cancellationToken);
                }
            }

            return new VerifyPaymentResponse
            {
                Success = false,
                Status = Core.Enums.PaymentStatus.Pending
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Stripe webhook processing failed");
            return new VerifyPaymentResponse
            {
                Success = false,
                Status = Core.Enums.PaymentStatus.Failed,
                ErrorMessage = ex.Message
            };
        }
    }
}
