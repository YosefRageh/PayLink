using System.Text.Json;
using PayLink.Application.Payments;
using PayLink.Domain.Entities;

namespace PayLink.Infrastructure.Billers;

public sealed class ElectroCoRestGateway : IBillerGateway
{
    public Task<BillerResult> SendAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payment);
        cancellationToken.ThrowIfCancellationRequested();

        var request = new ElectroCoPaymentRequest(
            payment.Id,
            payment.Reference,
            payment.Amount,
            payment.Total);

        var jsonRequest = JsonSerializer.Serialize(request);

        var parsedRequest =
            JsonSerializer.Deserialize<ElectroCoPaymentRequest>(jsonRequest);

        if (parsedRequest is null)
        {
            return Task.FromResult(new BillerResult(
                BillerOutcome.Unknown,
                "ElectroCo mock returned an invalid JSON request."));
        }

        var jsonResponse = JsonSerializer.Serialize(
            new ElectroCoPaymentResponse(
                true,
                "Payment accepted by ElectroCo REST mock."));

        var response =
            JsonSerializer.Deserialize<ElectroCoPaymentResponse>(jsonResponse);

        return Task.FromResult(response is null
            ? new BillerResult(BillerOutcome.Unknown, "Empty ElectroCo response.")
            : new BillerResult(
                response.Success ? BillerOutcome.Success : BillerOutcome.Failed,
                response.Message));
    }

    private sealed record ElectroCoPaymentRequest(
        Guid PaymentId,
        string Reference,
        decimal Amount,
        decimal Total);

    private sealed record ElectroCoPaymentResponse(
        bool Success,
        string? Message);
}
