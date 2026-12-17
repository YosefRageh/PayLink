using System.Globalization;
using PayLink.Application.Payments;
using PayLink.Domain.Entities;

namespace PayLink.Infrastructure.Billers;

public sealed class NetCoGateway : IBillerGateway
{
    public Task<BillerResult> SendAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payment);
        cancellationToken.ThrowIfCancellationRequested();

        var settlementRecord = string.Join(",",
            Escape(payment.Reference),
            payment.Id.ToString(),
            payment.Amount.ToString("F2", CultureInfo.InvariantCulture),
            payment.Total.ToString("F2", CultureInfo.InvariantCulture),
            "Accepted");

        if (string.IsNullOrWhiteSpace(settlementRecord))
        {
            return Task.FromResult(new BillerResult(
                BillerOutcome.Unknown,
                "NetCo could not create a settlement record."));
        }

        return Task.FromResult(new BillerResult(
            BillerOutcome.Success,
            "Payment accepted by NetCo mock. Settlement CSV record prepared."));
    }

    private static string Escape(string value)
    {
        if (value.Contains(",") || value.Contains('"') ||
            value.Contains("\r") || value.Contains("\n"))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        return value;
    }
}
