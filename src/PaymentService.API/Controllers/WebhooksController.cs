using Microsoft.AspNetCore.Mvc;
using PaymentService.Core.Entities;
using PaymentService.Core.Enums;
using PaymentService.Core.Interfaces;

namespace PaymentService.API.Controllers;

[ApiController]
[Route("api/webhooks")]
public class WebhooksController : ControllerBase
{
    private readonly IEnumerable<IPaymentProvider> _providers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<WebhooksController> _logger;

    public WebhooksController(
        IEnumerable<IPaymentProvider> providers,
        IUnitOfWork unitOfWork,
        ILogger<WebhooksController> logger)
    {
        _providers = providers;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    [HttpPost("stripe")]
    public async Task<IActionResult> StripeWebhook(CancellationToken cancellationToken)
    {
        return await ProcessWebhook(PaymentProvider.Stripe, cancellationToken);
    }

    [HttpPost("paystack")]
    public async Task<IActionResult> PaystackWebhook(CancellationToken cancellationToken)
    {
        return await ProcessWebhook(PaymentProvider.Paystack, cancellationToken);
    }

    [HttpPost("flutterwave")]
    public async Task<IActionResult> FlutterwaveWebhook(CancellationToken cancellationToken)
    {
        return await ProcessWebhook(PaymentProvider.Flutterwave, cancellationToken);
    }

    [HttpPost("nomba")]
    public async Task<IActionResult> NombaWebhook(CancellationToken cancellationToken)
    {
        return await ProcessWebhook(PaymentProvider.Nomba, cancellationToken);
    }

    private async Task<IActionResult> ProcessWebhook(
        PaymentProvider providerName,
        CancellationToken cancellationToken)
    {
        try
        {
            using var reader = new StreamReader(Request.Body);
            var payload = await reader.ReadToEndAsync(cancellationToken);
            var signature = Request.Headers["X-Webhook-Signature"].FirstOrDefault() 
                ?? Request.Headers["x-paystack-signature"].FirstOrDefault()
                ?? Request.Headers["verif-hash"].FirstOrDefault()
                ?? string.Empty;

            // Log webhook
            var webhookLog = new WebhookLog
            {
                Provider = providerName,
                Payload = payload,
                Signature = signature,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            };

            await _unitOfWork.Repository<WebhookLog>().AddAsync(webhookLog, cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);

            // Get provider
            var provider = _providers.FirstOrDefault(p => p.ProviderName == providerName);
            if (provider == null)
            {
                _logger.LogWarning("Provider {Provider} not found for webhook", providerName);
                return BadRequest();
            }

            // Validate signature
            var isValid = await provider.ValidateWebhookSignatureAsync(payload, signature, cancellationToken);
            if (!isValid)
            {
                _logger.LogWarning("Invalid webhook signature from {Provider}", providerName);
                webhookLog.ProcessedSuccessfully = false;
                webhookLog.ErrorMessage = "Invalid signature";
                await _unitOfWork.CommitAsync(cancellationToken);
                return Unauthorized();
            }

            // Process webhook
            var verifyResponse = await provider.ProcessWebhookAsync(payload, cancellationToken);
            
            if (!string.IsNullOrEmpty(verifyResponse.Reference))
            {
                var payment = await _unitOfWork.Repository<Payment>()
                    .FirstOrDefaultAsync(p => p.Reference == verifyResponse.Reference, cancellationToken);

                if (payment != null)
                {
                    payment.Status = verifyResponse.Status;
                    payment.PaidAt = verifyResponse.Status == Core.Enums.PaymentStatus.Success 
                        ? DateTime.UtcNow 
                        : null;
                    payment.CardLast4 = verifyResponse.CardLast4;
                    payment.CardBrand = verifyResponse.CardBrand;
                    payment.UpdatedAt = DateTime.UtcNow;
                    
                    await _unitOfWork.CommitAsync(cancellationToken);
                    
                    _logger.LogInformation(
                        "Webhook processed for payment {Reference}, status: {Status}",
                        payment.Reference,
                        payment.Status);
                }
            }

            webhookLog.ProcessedSuccessfully = true;
            await _unitOfWork.CommitAsync(cancellationToken);

            return Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Webhook processing failed for {Provider}", providerName);
            return StatusCode(500);
        }
    }
}
