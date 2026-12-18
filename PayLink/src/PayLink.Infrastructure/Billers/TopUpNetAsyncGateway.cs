using System.Text.Json;
using PayLink.Application.Payments;
using PayLink.Domain.Entities;

namespace PayLink.Infrastructure.Billers;

public sealed class TopUpNetAsyncGateway : IBillerGateway
{
    public Task<BillerResult> SendAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payment);
        cancellationToken.ThrowIfCancellationRequested();

        var request = new TopUpNetPaymentRequest(
            payment.Id,
            payment.Reference,
            payment.Amount,
            payment.Total);

        var jsonRequest = JsonSerializer.Serialize(request);

        var parsedRequest =
            JsonSerializer.Deserialize<TopUpNetPaymentRequest>(jsonRequest);

        if (parsedRequest is null)
        {
            return Task.FromResult(new BillerResult(
                BillerOutcome.Unknown,
                "TopUpNet returned an invalid request."));
        }

        var jsonResponse = JsonSerializer.Serialize(
            new TopUpNetPaymentResponse(
                true,
                "Pending",
                "Payment accepted and awaiting asynchronous confirmation."));

        var response =
            JsonSerializer.Deserialize<TopUpNetPaymentResponse>(jsonResponse);

        if (response is null || !response.Accepted)
        {
            return Task.FromResult(new BillerResult(
                BillerOutcome.Unknown,
                "TopUpNet returned an invalid response."));
        }

        return Task.FromResult(new BillerResult(
            BillerOutcome.Unknown,
            response.Message));
    }

    private sealed record TopUpNetPaymentRequest(
        Guid PaymentId,
        string Reference,
        decimal Amount,
        decimal Total);

    private sealed record TopUpNetPaymentResponse(
        bool Accepted,
        string Status,
        string Message);
}
