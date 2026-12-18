using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using PayLink.Application.Payments;
using PayLink.Domain.Entities;

namespace PayLink.Infrastructure.Billers;

/// <summary>
/// ElectroCo API v2 mock adapter. It models the changed v2 contract, integer
/// piaster amounts, and an HMAC-SHA256 request signature without calling an
/// external provider.
/// </summary>
public sealed class ElectroCoRestGateway : IBillerGateway
{
    private const string LocalMockSecret = "local-only-electroco-v2-demo-key";
    private readonly string _signingSecret;

    public ElectroCoRestGateway(IConfiguration? configuration = null)
    {
        _signingSecret = configuration?["Billers:ElectroCo:SigningSecret"];
        if (string.IsNullOrWhiteSpace(_signingSecret))
        {
            _signingSecret = LocalMockSecret;
        }
    }

    public Task<BillerResult> SendAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payment);
        cancellationToken.ThrowIfCancellationRequested();

        var request = CreateSignedRequest(payment, _signingSecret);
        var serializedRequest = JsonSerializer.Serialize(request);
        var receivedRequest = JsonSerializer.Deserialize<ElectroCoV2PaymentRequest>(serializedRequest);

        if (receivedRequest is null || !VerifySignature(receivedRequest, _signingSecret))
        {
            return Task.FromResult(new BillerResult(
                BillerOutcome.Unknown,
                "ElectroCo v2 rejected an invalid request signature."));
        }

        if (receivedRequest.ApiVersion != 2 ||
            receivedRequest.AmountPiasters <= 0 ||
            receivedRequest.TotalPiasters < receivedRequest.AmountPiasters)
        {
            return Task.FromResult(new BillerResult(
                BillerOutcome.Failed,
                "ElectroCo v2 request validation failed."));
        }

        // Simulated provider response. The real external REST call is intentionally
        // not performed by this coursework mock.
        var responseJson = JsonSerializer.Serialize(new ElectroCoV2PaymentResponse(
            true,
            "ElectroCo API v2 mock accepted the signed request."));
        var response = JsonSerializer.Deserialize<ElectroCoV2PaymentResponse>(responseJson);

        return Task.FromResult(response is null
            ? new BillerResult(BillerOutcome.Unknown, "Empty ElectroCo v2 response.")
            : new BillerResult(
                response.Success ? BillerOutcome.Success : BillerOutcome.Failed,
                response.Message));
    }

    private static ElectroCoV2PaymentRequest CreateSignedRequest(Payment payment, string secret)
    {
        var amountPiasters = checked((long)decimal.Round(payment.Amount * 100m, 0, MidpointRounding.AwayFromZero));
        var totalPiasters = checked((long)decimal.Round(payment.Total * 100m, 0, MidpointRounding.AwayFromZero));
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        var unsigned = new ElectroCoV2PaymentRequest(
            2,
            payment.Id,
            payment.Reference,
            amountPiasters,
            totalPiasters,
            timestamp,
            string.Empty);

        return unsigned with { Signature = Sign(unsigned, secret) };
    }

    private static string Sign(ElectroCoV2PaymentRequest request, string secret)
    {
        var canonical = string.Join("\n",
            request.ApiVersion.ToString(System.Globalization.CultureInfo.InvariantCulture),
            request.TransactionId.ToString("D"),
            request.ClientReference,
            request.AmountPiasters.ToString(System.Globalization.CultureInfo.InvariantCulture),
            request.TotalPiasters.ToString(System.Globalization.CultureInfo.InvariantCulture),
            request.TimestampUnixSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));

        var key = Encoding.UTF8.GetBytes(secret);
        var data = Encoding.UTF8.GetBytes(canonical);
        return Convert.ToHexString(HMACSHA256.HashData(key, data));
    }

    private static bool VerifySignature(ElectroCoV2PaymentRequest request, string secret)
    {
        try
        {
            var expected = Convert.FromHexString(Sign(request with { Signature = string.Empty }, secret));
            var supplied = Convert.FromHexString(request.Signature);
            return CryptographicOperations.FixedTimeEquals(expected, supplied);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private sealed record ElectroCoV2PaymentRequest(
        int ApiVersion,
        Guid TransactionId,
        string ClientReference,
        long AmountPiasters,
        long TotalPiasters,
        long TimestampUnixSeconds,
        string Signature);

    private sealed record ElectroCoV2PaymentResponse(bool Success, string? Message);
}
