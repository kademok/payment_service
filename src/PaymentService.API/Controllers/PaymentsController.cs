using Microsoft.AspNetCore.Mvc;
using PaymentService.Application.DTOs;
using PaymentService.Application.Services;

namespace PaymentService.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly ILogger<PaymentsController> _logger;

    public PaymentsController(
        IPaymentService paymentService,
        ILogger<PaymentsController> logger)
    {
        _paymentService = paymentService;
        _logger = logger;
    }

    [HttpPost("initiate")]
    public async Task<ActionResult<PaymentResponseDto>> InitiatePayment(
        [FromBody] InitiatePaymentDto dto,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _paymentService.InitiatePaymentAsync(dto, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Payment initiation failed");
            return StatusCode(500, new { error = "Payment initiation failed" });
        }
    }

    [HttpGet("{reference}/verify")]
    public async Task<ActionResult<PaymentResponseDto>> VerifyPayment(
        string reference,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _paymentService.VerifyPaymentAsync(reference, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Payment verification failed: {Reference}", reference);
            return StatusCode(500, new { error = "Payment verification failed" });
        }
    }

    [HttpPost("{reference}/refund")]
    public async Task<ActionResult<PaymentResponseDto>> RefundPayment(
        string reference,
        [FromBody] RefundPaymentDto dto,
        CancellationToken cancellationToken)
    {
        dto.Reference = reference;
        
        try
        {
            var result = await _paymentService.RefundPaymentAsync(dto, cancellationToken);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Refund failed: {Reference}", reference);
            return StatusCode(500, new { error = "Refund failed" });
        }
    }

    [HttpGet("{reference}")]
    public async Task<ActionResult> GetPayment(
        string reference,
        CancellationToken cancellationToken)
    {
        var payment = await _paymentService.GetPaymentAsync(reference, cancellationToken);
        
        if (payment == null)
        {
            return NotFound(new { error = "Payment not found" });
        }

        return Ok(payment);
    }

    [HttpGet("customer/{email}")]
    public async Task<ActionResult> GetCustomerPayments(
        string email,
        CancellationToken cancellationToken)
    {
        var payments = await _paymentService.GetCustomerPaymentsAsync(email, cancellationToken);
        return Ok(payments);
    }
}
