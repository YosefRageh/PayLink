using System.Globalization;
using System.Text;
using PayLink.Domain.Constants;
using PayLink.Domain.Enums;

namespace PayLink.Application.Payments;

public sealed class NetCoSettlementExportService
{
    private readonly IPaymentRepository _paymentRepository;

    public NetCoSettlementExportService(IPaymentRepository paymentRepository)
    {
        _paymentRepository = paymentRepository;
    }

    public async Task<byte[]> ExportAsync()
    {
        var payments = await _paymentRepository.GetByBillerAndStatusAsync(
            BillerServiceIds.NetCo,
            PaymentStatus.Completed);

        var csv = new StringBuilder();
        csv.AppendLine("PaymentId,Reference,Amount,Fee,Total,Status");

        foreach (var payment in payments)
        {
            csv.Append(Escape(payment.Id.ToString()));
            csv.Append(',');
            csv.Append(Escape(payment.Reference));
            csv.Append(',');
            csv.Append(payment.Amount.ToString("F2", CultureInfo.InvariantCulture));
            csv.Append(',');
            csv.Append(payment.Fee.ToString("F2", CultureInfo.InvariantCulture));
            csv.Append(',');
            csv.Append(payment.Total.ToString("F2", CultureInfo.InvariantCulture));
            csv.Append(',');
            csv.AppendLine(payment.Status.ToString());
        }

        var encoding = new UTF8Encoding(true);
        var preamble = encoding.GetPreamble();
        var content = encoding.GetBytes(csv.ToString());
        var result = new byte[preamble.Length + content.Length];

        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(content, 0, result, preamble.Length, content.Length);

        return result;
    }

    private static string Escape(string value)
    {
        if (value.Contains(',') || value.Contains('"') ||
            value.Contains('\r') || value.Contains('\n'))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        return value;
    }
}
