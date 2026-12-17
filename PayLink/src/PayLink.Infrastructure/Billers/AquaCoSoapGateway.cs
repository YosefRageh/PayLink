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

    public Task<BillerResult> SendAsync(Payment payment, CancellationToken cancellationToken = default)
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
}
