using System.Globalization;
using System.Text;
using PayLink.Domain.Constants;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;

namespace PayLink.Application.Payments;

public sealed record SettlementDiscrepancy(
    Guid? PaymentId,
    string? Reference,
    string Code,
    string Details,
    PaymentStatus? PayLinkStatus,
    PaymentStatus? SettlementStatus);

public sealed record SettlementReconciliationResult(
    int TotalRecords,
    int MatchedRecords,
    IReadOnlyList<SettlementDiscrepancy> Discrepancies);

public sealed class NetCoSettlementReconciliationService
{
    private static readonly string[] ExpectedHeaders =
    {
        "PaymentId",
        "Reference",
        "Amount",
        "Fee",
        "Total",
        "Status"
    };

    private readonly IPaymentRepository _paymentRepository;

    public NetCoSettlementReconciliationService(
        IPaymentRepository paymentRepository)
    {
        _paymentRepository = paymentRepository;
    }

    public async Task<SettlementReconciliationResult> ReconcileAsync(
        Stream settlementFile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settlementFile);

        if (!settlementFile.CanRead)
            throw new ArgumentException(
                "Settlement stream must be readable.",
                nameof(settlementFile));

        using var reader = new StreamReader(
            settlementFile,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true,
            leaveOpen: true);

        var header = await reader.ReadLineAsync(cancellationToken);

        if (header is null)
            throw new FormatException("Settlement file is empty.");

        var headers = ParseCsvLine(header);

        if (!headers.SequenceEqual(
                ExpectedHeaders,
                StringComparer.OrdinalIgnoreCase))
        {
            throw new FormatException(
                "Settlement CSV headers do not match the expected format.");
        }

        var discrepancies = new List<SettlementDiscrepancy>();
        var processedPaymentIds = new HashSet<Guid>();

        var totalRecords = 0;
        var matchedRecords = 0;
        var lineNumber = 1;

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lineNumber++;

            if (string.IsNullOrWhiteSpace(line))
                continue;

            totalRecords++;

            var fields = ParseCsvLine(line);

            if (fields.Count != ExpectedHeaders.Length)
            {
                discrepancies.Add(new SettlementDiscrepancy(
                    null,
                    null,
                    "InvalidRecord",
                    $"Line {lineNumber}: Expected 6 CSV columns but found {fields.Count}.",
                    null,
                    null));

                continue;
            }

            if (!Guid.TryParse(fields[0], out var paymentId) ||
                paymentId == Guid.Empty ||
                !decimal.TryParse(
                    fields[2],
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out var amount) ||
                !decimal.TryParse(
                    fields[3],
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out var fee) ||
                !decimal.TryParse(
                    fields[4],
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out var total) ||
                !Enum.TryParse<PaymentStatus>(
                    fields[5],
                    true,
                    out var settlementStatus) ||
                !Enum.IsDefined(typeof(PaymentStatus), settlementStatus))
            {
                discrepancies.Add(new SettlementDiscrepancy(
                    Guid.TryParse(fields[0], out var parsedId)
                        ? parsedId
                        : null,
                    fields[1],
                    "InvalidRecord",
                    $"Line {lineNumber}: Invalid payment ID, amount, fee, total, or status.",
                    null,
                    null));

                continue;
            }

            if (!processedPaymentIds.Add(paymentId))
            {
                discrepancies.Add(new SettlementDiscrepancy(
                    paymentId,
                    fields[1],
                    "DuplicateRecord",
                    $"Payment {paymentId} appears more than once in the settlement file.",
                    null,
                    settlementStatus));

                continue;
            }

            var payment = await _paymentRepository.GetByIdAsync(paymentId);

            if (payment is null)
            {
                discrepancies.Add(new SettlementDiscrepancy(
                    paymentId,
                    fields[1],
                    "PaymentNotFound",
                    "The settlement file references a payment that does not exist in PayLink.",
                    null,
                    settlementStatus));

                continue;
            }

            var recordHasDiscrepancy = false;

            if (payment.BillerServiceId != BillerServiceIds.NetCo)
            {
                discrepancies.Add(new SettlementDiscrepancy(
                    paymentId,
                    fields[1],
                    "BillerMismatch",
                    "The payment does not belong to NetCo.",
                    payment.Status,
                    settlementStatus));

                continue;
            }

            if (!string.Equals(
                    payment.Reference,
                    fields[1],
                    StringComparison.Ordinal))
            {
                discrepancies.Add(new SettlementDiscrepancy(
                    paymentId,
                    fields[1],
                    "ReferenceMismatch",
                    "The settlement reference differs from the PayLink reference.",
                    payment.Status,
                    settlementStatus));

                recordHasDiscrepancy = true;
            }

            if (payment.Amount != amount)
            {
                discrepancies.Add(new SettlementDiscrepancy(
                    paymentId,
                    fields[1],
                    "AmountMismatch",
                    $"PayLink amount: {payment.Amount}; settlement amount: {amount}.",
                    payment.Status,
                    settlementStatus));

                recordHasDiscrepancy = true;
            }

            if (payment.Fee != fee)
            {
                discrepancies.Add(new SettlementDiscrepancy(
                    paymentId,
                    fields[1],
                    "FeeMismatch",
                    $"PayLink fee: {payment.Fee}; settlement fee: {fee}.",
                    payment.Status,
                    settlementStatus));

                recordHasDiscrepancy = true;
            }

            if (payment.Total != total)
            {
                discrepancies.Add(new SettlementDiscrepancy(
                    paymentId,
                    fields[1],
                    "TotalMismatch",
                    $"PayLink total: {payment.Total}; settlement total: {total}.",
                    payment.Status,
                    settlementStatus));

                recordHasDiscrepancy = true;
            }

            if (payment.Status != settlementStatus)
            {
                discrepancies.Add(new SettlementDiscrepancy(
                    paymentId,
                    fields[1],
                    "StatusMismatch",
                    $"PayLink status: {payment.Status}; settlement status: {settlementStatus}.",
                    payment.Status,
                    settlementStatus));

                recordHasDiscrepancy = true;
            }

            if (!recordHasDiscrepancy)
                matchedRecords++;
        }

        return new SettlementReconciliationResult(
            totalRecords,
            matchedRecords,
            discrepancies);
    }

    private static List<string> ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var insideQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var character = line[i];

            if (character == '"')
            {
                if (insideQuotes &&
                    i + 1 < line.Length &&
                    line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    insideQuotes = !insideQuotes;
                }
            }
            else if (character == ',' && !insideQuotes)
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(character);
            }
        }

        if (insideQuotes)
            throw new FormatException("CSV row contains an unclosed quoted field.");

        fields.Add(current.ToString());

        return fields;
    }
}
