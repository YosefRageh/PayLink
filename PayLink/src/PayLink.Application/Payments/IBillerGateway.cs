using PayLink.Domain.Entities;

namespace PayLink.Application.Payments;

public interface IBillerGateway
{
    Task<BillerResult> SendAsync(
        Payment payment,
        CancellationToken cancellationToken = default);

    Task<BillerResult> QueryStatusAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payment);
        cancellationToken.ThrowIfCancellationRequested();

        // Safe fallback until a provider-specific status endpoint is configured.
        // Never resend a payment to resolve an Unknown outcome.
        return Task.FromResult(new BillerResult(
            BillerOutcome.Unknown,
            "Biller status query is not configured for this gateway."));
    }
}
