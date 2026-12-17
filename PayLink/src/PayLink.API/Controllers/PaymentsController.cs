using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using PayLink.Application.Payments;

namespace PayLink.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class PaymentsController : ControllerBase
{
    private readonly PaymentProcessingService _paymentProcessingService;
    private readonly TopUpNetCallbackService _callbackService;
    private readonly PaymentFeeCalculator _feeCalculator;
    private readonly IConfiguration _configuration;

    public PaymentsController(
        PaymentProcessingService paymentProcessingService,
        TopUpNetCallbackService callbackService,
        IConfiguration configuration,
        PaymentFeeCalculator feeCalculator)
    {
        _paymentProcessingService = paymentProcessingService;
        _callbackService = callbackService;
        _configuration = configuration;
        _feeCalculator = feeCalculator;
    }

    [HttpPost("quote")]
    [ProducesResponseType(typeof(PaymentQuoteResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<PaymentQuoteResponse> QuotePayment(
        [FromBody] PaymentQuoteRequest request)
    {
        try
        {
            var fee = _feeCalculator.Calculate(
                request.BillerServiceId,
                request.Amount);

            return Ok(new PaymentQuoteResponse(
                request.Amount,
                fee,
                request.Amount + fee));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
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
            // The server calculates the fee. A caller-supplied fee is ignored.
            var fee = _feeCalculator.Calculate(
                request.BillerServiceId,
                request.Amount);

            var command = new CreatePaymentCommand(
                Guid.NewGuid(),
                $"PAY-{Guid.NewGuid():N}",
                idempotencyKey,
                request.WalletId,
                request.BillerServiceId,
                request.Amount,
                fee);

            var payment = await _paymentProcessingService.ProcessAsync(command);
            return Ok(ToResponse(payment));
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

    [HttpPost("topupnet/callback")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PaymentResponse>> TopUpNetCallback(
        [FromBody] TopUpNetCallbackRequest request,
        [FromHeader(Name = "X-TopUpNet-Secret")] string? callbackSecret)
    {
        var configuredSecret = _configuration[
            "Billers:TopUpNet:CallbackSecret"];

        if (string.IsNullOrWhiteSpace(configuredSecret) ||
            string.IsNullOrEmpty(callbackSecret))
        {
            return Unauthorized();
        }

        var expectedBytes = Encoding.UTF8.GetBytes(configuredSecret);
        var suppliedBytes = Encoding.UTF8.GetBytes(callbackSecret);

        if (expectedBytes.Length != suppliedBytes.Length ||
            !CryptographicOperations.FixedTimeEquals(
                expectedBytes, suppliedBytes))
        {
            return Unauthorized();
        }

        try
        {
            var payment = await _callbackService.HandleAsync(
                request.PaymentId,
                request.Succeeded,
                request.Message);

            return Ok(ToResponse(payment));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
            when (exception.Message == "Payment was not found." ||
                  exception.Message == "Wallet was not found.")
        {
            return NotFound(new { error = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new { error = exception.Message });
        }
    }

    private static PaymentResponse ToResponse(
        PayLink.Domain.Entities.Payment payment)
    {
        return new PaymentResponse(
            payment.Id,
            payment.Reference,
            payment.Status.ToString(),
            payment.Amount,
            payment.Fee,
            payment.Total);
    }
}

public sealed record PaymentQuoteRequest(
    Guid BillerServiceId,
    decimal Amount);

public sealed record PaymentQuoteResponse(
    decimal Amount,
    decimal Fee,
    decimal Total);

public sealed record CreatePaymentRequest(
    Guid WalletId,
    Guid BillerServiceId,
    decimal Amount,
    decimal? Fee = null);

public sealed record TopUpNetCallbackRequest(
    Guid PaymentId,
    bool Succeeded,
    string? Message);

public sealed record PaymentResponse(
    Guid PaymentId,
    string Reference,
    string Status,
    decimal Amount,
    decimal Fee,
    decimal Total);