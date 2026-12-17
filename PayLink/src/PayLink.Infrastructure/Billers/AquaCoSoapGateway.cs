using System.Xml.Linq;
using PayLink.Application.Payments;
using PayLink.Domain.Entities;

namespace PayLink.Infrastructure.Billers;

public sealed class AquaCoSoapGateway : IBillerGateway
{
    private static readonly XNamespace Soap =
        "http://schemas.xmlsoap.org/soap/envelope/";

    private static readonly XNamespace Aqua =
        "https://paylink.mock/aquaco";

    public Task<BillerResult> SendAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payment);
        cancellationToken.ThrowIfCancellationRequested();

        var request = new XDocument(
            new XElement(Soap + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", Soap),
                new XAttribute(XNamespace.Xmlns + "aqua", Aqua),
                new XElement(Soap + "Body",
                    new XElement(Aqua + "SubmitPayment",
                        new XElement(Aqua + "PaymentId", payment.Id),
                        new XElement(Aqua + "Reference", payment.Reference),
                        new XElement(Aqua + "Amount", payment.Amount),
                        new XElement(Aqua + "Total", payment.Total)))));

        var paymentRequest = request
            .Descendants(Aqua + "SubmitPayment")
            .FirstOrDefault();

        if (paymentRequest is null)
        {
            return Task.FromResult(new BillerResult(
                BillerOutcome.Unknown,
                "AquaCo SOAP request is invalid."));
        }

        var response = new XDocument(
            new XElement(Soap + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", Soap),
                new XElement(Soap + "Body",
                    new XElement(Aqua + "SubmitPaymentResponse",
                        new XElement(Aqua + "Success", true),
                        new XElement(Aqua + "Message",
                            "Payment accepted by AquaCo SOAP mock.")))));

        var responseBody = response
            .Descendants(Aqua + "SubmitPaymentResponse")
            .FirstOrDefault();

        if (responseBody is null)
        {
            return Task.FromResult(new BillerResult(
                BillerOutcome.Unknown,
                "AquaCo returned an invalid SOAP response."));
        }

        var success = bool.TryParse(
            responseBody.Element(Aqua + "Success")?.Value,
            out var result) && result;

        var message = responseBody.Element(Aqua + "Message")?.Value;

        return Task.FromResult(new BillerResult(
            success ? BillerOutcome.Success : BillerOutcome.Failed,
            message));
    }

    public Task<BillerResult> QueryStatusAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payment);
        cancellationToken.ThrowIfCancellationRequested();

        var request = new XDocument(
            new XElement(Soap + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", Soap),
                new XAttribute(XNamespace.Xmlns + "aqua", Aqua),
                new XElement(Soap + "Body",
                    new XElement(Aqua + "GetPaymentStatus",
                        new XElement(Aqua + "PaymentId", payment.Id)))));

        var statusRequest = request
            .Descendants(Aqua + "GetPaymentStatus")
            .FirstOrDefault();

        if (statusRequest is null)
        {
            return Task.FromResult(new BillerResult(
                BillerOutcome.Unknown,
                "AquaCo status query request is invalid."));
        }

        // Local mock response. A real integration must call
        // AquaCo's official SOAP status operation.
        var response = new XDocument(
            new XElement(Soap + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", Soap),
                new XElement(Soap + "Body",
                    new XElement(Aqua + "GetPaymentStatusResponse",
                        new XElement(Aqua + "PaymentId", payment.Id),
                        new XElement(Aqua + "Status", "Pending"),
                        new XElement(Aqua + "Message",
                            "Payment status is still pending according to AquaCo SOAP mock.")))));

        var responseBody = response
            .Descendants(Aqua + "GetPaymentStatusResponse")
            .FirstOrDefault();

        if (responseBody is null)
        {
            return Task.FromResult(new BillerResult(
                BillerOutcome.Unknown,
                "AquaCo returned an invalid status response."));
        }

        var status = responseBody.Element(Aqua + "Status")?.Value;
        var message = responseBody.Element(Aqua + "Message")?.Value;

        var outcome = status?.Trim().ToUpperInvariant() switch
        {
            "COMPLETED" => BillerOutcome.Success,
            "FAILED" => BillerOutcome.Failed,
            "PENDING" => BillerOutcome.Unknown,
            _ => BillerOutcome.Unknown
        };

        return Task.FromResult(new BillerResult(
            outcome,
            message ?? "AquaCo returned no status message."));
    }
}
