using System.Globalization;
using System.Text;
using PayLink.Application.Payments;
using PayLink.Domain.Constants;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;

namespace PayLink.Tests.Application;

public class NetCoSettlementExportTests
{
    [Fact]
    public async Task ExportAsync_ShouldReturnEscapedInvariantCsvWithUtf8Bom()
    {
        var payment = CreateCompletedPayment("PAY,\"001");
        var repository = new FakePaymentRepository(new[] { payment });
        var service = new NetCoSettlementExportService(repository);

        var previousCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("fr-FR");

            var result = await service.ExportAsync();
            var csv = Encoding.UTF8.GetString(result);

            Assert.StartsWith(
                "\uFEFFPaymentId,Reference,Amount,Fee,Total,Status",
                csv);

            var expectedRow =
                $"{payment.Id},\"PAY,\"\"001\",100.00,2.50,102.50,Completed";

            Assert.Contains(expectedRow, csv);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }

        Assert.Equal(BillerServiceIds.NetCo, repository.RequestedBillerServiceId);
        Assert.Equal(PaymentStatus.Completed, repository.RequestedStatus);
    }

    [Fact]
    public async Task ExportAsync_WhenNoPaymentsExist_ShouldReturnHeaderOnly()
    {
        var repository = new FakePaymentRepository(Array.Empty<Payment>());
        var service = new NetCoSettlementExportService(repository);

        var result = await service.ExportAsync();
        var csv = Encoding.UTF8.GetString(result);

        Assert.Equal(
            "\uFEFFPaymentId,Reference,Amount,Fee,Total,Status" + Environment.NewLine,
            csv);

        Assert.Equal(BillerServiceIds.NetCo, repository.RequestedBillerServiceId);
        Assert.Equal(PaymentStatus.Completed, repository.RequestedStatus);
    }

    private static Payment CreateCompletedPayment(string reference)
    {
        var payment = new Payment(
            Guid.NewGuid(),
            reference,
            "NETCO-SETTLEMENT-001",
            Guid.NewGuid(),
            BillerServiceIds.NetCo,
            100m,
            2.50m);

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Completed);

        return payment;
    }

    private sealed class FakePaymentRepository : IPaymentRepository
    {
        private readonly IReadOnlyList<Payment> _payments;

        public Guid? RequestedBillerServiceId { get; private set; }
        public PaymentStatus? RequestedStatus { get; private set; }

        public FakePaymentRepository(IReadOnlyList<Payment> payments)
        {
            _payments = payments;
        }

        public Payment? FindByIdempotencyKey(Guid walletId, string idempotencyKey)
            => null;

        public Task<Payment?> GetByIdAsync(Guid paymentId)
            => Task.FromResult<Payment?>(null);

        public bool TryAdd(Payment payment) => false;

        public void Add(Payment payment)
            => throw new NotSupportedException();

        public Task SaveChangesAsync() => Task.CompletedTask;

        public Task<IReadOnlyList<Payment>> GetByBillerAndStatusAsync(
            Guid billerServiceId,
            PaymentStatus status)
        {
            RequestedBillerServiceId = billerServiceId;
            RequestedStatus = status;
            return Task.FromResult(_payments);
        }
    }
}