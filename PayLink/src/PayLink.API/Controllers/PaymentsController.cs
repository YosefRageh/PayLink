using Microsoft.AspNetCore.Mvc;
using PayLink.Application.Payments;

namespace PayLink.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class PaymentsController : ControllerBase
{
    private readonly PaymentProcessingService _paymentProcessingService;

    public PaymentsController(PaymentProcessingService paymentProcessingService)
    {
        _paymentProcessingService = paymentProcessingService;
    }

    [HttpPost]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PaymentResponse>> CreatePayment(
        [FromBody] CreatePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return BadRequest("Idempotency-Key header is required.");

        try
        {
            var command = new CreatePaymentCommand(
                Guid.NewGuid(),
                $"PAY-{Guid.NewGuid():N}",
                idempotencyKey,
                request.WalletId,
                request.BillerServiceId,
                request.Amount,
                request.Fee);

            var payment = await _paymentProcessingService.ProcessAsync(command);

            return Ok(new PaymentResponse(
                payment.Id,
                payment.Reference,
                payment.Status.ToString(),
                payment.Amount,
                payment.Fee,
                payment.Total));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
            when (exception.Message == "Wallet was not found.")
        {
            return NotFound(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { error = exception.Message });
        }
    }
}

public sealed record CreatePaymentRequest(
    Guid WalletId,
    Guid BillerServiceId,
    decimal Amount,
    decimal Fee);

public sealed record PaymentResponse(
    Guid PaymentId,
    string Reference,
    string Status,
    decimal Amount,
    decimal Fee,
    decimal Total);
