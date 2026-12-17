using System.Globalization;
using System.Text;
using PayLink.Application.Payments;
using PayLink.Domain.Constants;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;

namespace PayLink.Tests.Application;

public class NetCoSettlementReconciliationTests
{
    private sealed class FakePaymentRepository : IPaymentRepository
    {
        private readonly Dictionary<Guid, Payment> _payments;

        public FakePaymentRepository(params Payment[] payments)
        {
            _payments = payments.ToDictionary(payment => payment.Id);
        }

        public Payment? FindByIdempotencyKey(Guid walletId, string idempotencyKey)
            => _payments.Values.FirstOrDefault(payment =>
                payment.WalletId == walletId &&
                payment.IdempotencyKey == idempotencyKey);

        public Task<Payment?> GetByIdAsync(Guid paymentId)
        {
            _payments.TryGetValue(paymentId, out var payment);
            return Task.FromResult(payment);
        }

        public bool TryAdd(Payment payment) => false;

        public void Add(Payment payment)
            => throw new NotSupportedException();

        public Task SaveChangesAsync() => Task.CompletedTask;

        public Task<IReadOnlyList<Payment>> GetByBillerAndStatusAsync(
            Guid billerServiceId,
            PaymentStatus status)
        {
            IReadOnlyList<Payment> result = _payments.Values
                .Where(payment =>
                    payment.BillerServiceId == billerServiceId &&
                    payment.Status == status)
                .ToList();

            return Task.FromResult(result);
        }
    }

    private static Payment CreatePayment(
        PaymentStatus status = PaymentStatus.Completed,
        decimal amount = 100m,
        decimal fee = 2.50m,
        string reference = "NETCO-001")
    {
        var payment = new Payment(
            Guid.NewGuid(),
            reference,
            Guid.NewGuid().ToString("N"),
            Guid.NewGuid(),
            BillerServiceIds.NetCo,
            amount,
            fee);

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);

        if (status == PaymentStatus.Completed)
        {
            payment.TransitionTo(PaymentStatus.Completed);
        }
        else if (status == PaymentStatus.Failed)
        {
            payment.TransitionTo(PaymentStatus.Failed);
        }
        else
        {
            throw new ArgumentException(
                "Test payment status must be Completed or Failed.",
                nameof(status));
        }

        return payment;
    }

    private static string CreateCsvRow(
        Payment payment,
        string? reference = null,
        decimal? amount = null,
        decimal? fee = null,
        decimal? total = null,
        PaymentStatus? status = null)
    {
        return string.Join(",",
            payment.Id,
            Escape(reference ?? payment.Reference),
            (amount ?? payment.Amount).ToString("F2", CultureInfo.InvariantCulture),
            (fee ?? payment.Fee).ToString("F2", CultureInfo.InvariantCulture),
            (total ?? payment.Total).ToString("F2", CultureInfo.InvariantCulture),
            (status ?? payment.Status).ToString());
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

    private static Task<SettlementReconciliationResult> ReconcileAsync(
        FakePaymentRepository repository,
        string csv)
    {
        var service = new NetCoSettlementReconciliationService(repository);
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));

        return service.ReconcileAsync(stream);
    }

    private const string Header =
        "PaymentId,Reference,Amount,Fee,Total,Status";

    [Fact]
    public async Task ReconcileAsync_WhenRecordsMatch_ShouldReportMatchedRecord()
    {
        var payment = CreatePayment();
        var csv = Header + Environment.NewLine + CreateCsvRow(payment);

        var result = await ReconcileAsync(
            new FakePaymentRepository(payment),
            csv);

        Assert.Equal(1, result.TotalRecords);
        Assert.Equal(1, result.MatchedRecords);
        Assert.Empty(result.Discrepancies);
    }

    [Fact]
    public async Task ReconcileAsync_WhenPaymentIsFailedButSettlementIsCompleted_ShouldFlagStatusMismatch()
    {
        var payment = CreatePayment(PaymentStatus.Failed);
        var csv = Header + Environment.NewLine +
                  CreateCsvRow(payment, status: PaymentStatus.Completed);

        var result = await ReconcileAsync(
            new FakePaymentRepository(payment),
            csv);

        var discrepancy = Assert.Single(result.Discrepancies);

        Assert.Equal("StatusMismatch", discrepancy.Code);
        Assert.Equal(payment.Id, discrepancy.PaymentId);
        Assert.Equal(PaymentStatus.Failed, discrepancy.PayLinkStatus);
        Assert.Equal(PaymentStatus.Completed, discrepancy.SettlementStatus);
        Assert.Equal(0, result.MatchedRecords);
    }

    [Fact]
    public async Task ReconcileAsync_WhenAmountDiffers_ShouldFlagAmountMismatch()
    {
        var payment = CreatePayment();
        var csv = Header + Environment.NewLine +
                  CreateCsvRow(payment, amount: 125m, total: 127.50m);

        var result = await ReconcileAsync(
            new FakePaymentRepository(payment),
            csv);

        Assert.Contains(
            result.Discrepancies,
            discrepancy => discrepancy.Code == "AmountMismatch");

        Assert.Contains(
            result.Discrepancies,
            discrepancy => discrepancy.Code == "TotalMismatch");

        Assert.Equal(0, result.MatchedRecords);
    }

    [Fact]
    public async Task ReconcileAsync_WhenPaymentDoesNotExist_ShouldFlagPaymentNotFound()
    {
        var payment = CreatePayment();
        var csv = Header + Environment.NewLine + CreateCsvRow(payment);

        var result = await ReconcileAsync(
            new FakePaymentRepository(),
            csv);

        var discrepancy = Assert.Single(result.Discrepancies);

        Assert.Equal("PaymentNotFound", discrepancy.Code);
        Assert.Equal(payment.Id, discrepancy.PaymentId);
    }

    [Fact]
    public async Task ReconcileAsync_WhenPaymentAppearsTwice_ShouldFlagDuplicateRecord()
    {
        var payment = CreatePayment();

        var csv = Header + Environment.NewLine +
                  CreateCsvRow(payment) + Environment.NewLine +
                  CreateCsvRow(payment);

        var result = await ReconcileAsync(
            new FakePaymentRepository(payment),
            csv);

        Assert.Equal(2, result.TotalRecords);
        Assert.Equal(1, result.MatchedRecords);

        var discrepancy = Assert.Single(result.Discrepancies);
        Assert.Equal("DuplicateRecord", discrepancy.Code);
        Assert.Equal(payment.Id, discrepancy.PaymentId);
    }

    [Fact]
    public async Task ReconcileAsync_WithInvalidHeaders_ShouldThrowFormatException()
    {
        var result = ReconcileAsync(
            new FakePaymentRepository(),
            "Id,Amount,Status" + Environment.NewLine);

        await Assert.ThrowsAsync<FormatException>(() => result);
    }
}
