using PayLink.Application.Payments;
using PayLink.Application.Wallets;
using PayLink.Domain.Constants;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;

namespace PayLink.Tests.Application;

public class TopUpNetCallbackTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid WalletId = Guid.NewGuid();

    private sealed class FakePaymentRepository : IPaymentRepository
    {
        private readonly Payment _payment;

        public FakePaymentRepository(Payment payment)
        {
            _payment = payment;
        }

        public Payment? FindByIdempotencyKey(Guid walletId, string idempotencyKey)
        {
            return _payment.WalletId == walletId &&
                   _payment.IdempotencyKey == idempotencyKey
                ? _payment
                : null;
        }

        public Task<Payment?> GetByIdAsync(Guid paymentId)
        {
            return Task.FromResult<Payment?>(
                paymentId == _payment.Id ? _payment : null);
        }

        public bool TryAdd(Payment payment) => false;

        public void Add(Payment payment)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<Payment>> GetByBillerAndStatusAsync(
            Guid billerServiceId,
            PaymentStatus status)
        {
            IReadOnlyList<Payment> payments = Array.Empty<Payment>();
            return Task.FromResult(payments);
        }

        public Task SaveChangesAsync() => Task.CompletedTask;
    }
    private sealed class FakeWalletRepository : IWalletRepository
    {
        private readonly Wallet _wallet;

        public FakeWalletRepository(Wallet wallet)
        {
            _wallet = wallet;
        }

        public Task<Wallet?> GetByIdAsync(Guid walletId)
        {
            return Task.FromResult<Wallet?>(
                walletId == _wallet.Id ? _wallet : null);
        }

        public Task SaveChangesAsync() => Task.CompletedTask;
    }

    private static (Payment Payment, Wallet Wallet, TopUpNetCallbackService Service)
            CreateScenario(Guid? billerServiceId = null)
    {
        var payment = new Payment(
            Guid.NewGuid(),
            "PAY-TOPUP-001",
            "TOPUP-CALLBACK-001",
            WalletId,
            billerServiceId ?? BillerServiceIds.TopUpNet,
            100m,
            2.50m);

        var wallet = new Wallet(WalletId, UserId);
        wallet.Deposit(500m, Guid.NewGuid());
        wallet.HoldFunds(payment.Total, payment.Id);

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Unknown);

        var service = new TopUpNetCallbackService(
            new FakePaymentRepository(payment),
            new FakeWalletRepository(wallet));

        return (payment, wallet, service);
    }

    [Fact]
    public async Task HandleAsync_WhenSuccessful_ShouldCompleteAndCaptureFunds()
    {
        var (payment, wallet, service) = CreateScenario();

        var result = await service.HandleAsync(
            payment.Id, true, "Payment completed.");

        Assert.Equal(PaymentStatus.Completed, result.Status);
        Assert.Equal(397.50m, wallet.AvailableBalance);
        Assert.Equal(0m, wallet.HeldBalance);
    }

    [Fact]
    public async Task HandleAsync_WhenFailed_ShouldFailAndReleaseFunds()
    {
        var (payment, wallet, service) = CreateScenario();

        var result = await service.HandleAsync(
            payment.Id, false, "Payment rejected.");

        Assert.Equal(PaymentStatus.Failed, result.Status);
        Assert.Equal(500m, wallet.AvailableBalance);
        Assert.Equal(0m, wallet.HeldBalance);
    }

    [Fact]
    public async Task HandleAsync_WhenSameCallbackIsRepeated_ShouldNotDuplicateLedgerEntries()
    {
        var (payment, wallet, service) = CreateScenario();

        await service.HandleAsync(payment.Id, true, "Payment completed.");
        var entriesAfterFirstCallback = wallet.Entries.Count;

        await service.HandleAsync(payment.Id, true, "Payment completed.");

        Assert.Equal(PaymentStatus.Completed, payment.Status);
        Assert.Equal(entriesAfterFirstCallback, wallet.Entries.Count);
        Assert.Equal(397.50m, wallet.AvailableBalance);
        Assert.Equal(0m, wallet.HeldBalance);
    }

    [Fact]
    public async Task HandleAsync_WhenPaymentBelongsToAnotherBiller_ShouldRejectCallback()
    {
        var (payment, wallet, service) =
            CreateScenario(Guid.NewGuid());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.HandleAsync(payment.Id, true, "Unexpected callback."));

        Assert.Equal(PaymentStatus.Unknown, payment.Status);
        Assert.Equal(102.50m, wallet.HeldBalance);
    }

    [Fact]
    public async Task HandleAsync_WhenPaymentIsNotUnknown_ShouldRejectCallback()
    {
        var (payment, wallet, service) = CreateScenario();

        payment.TransitionTo(PaymentStatus.Failed);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.HandleAsync(payment.Id, true, "Late callback."));

        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Equal(102.50m, wallet.HeldBalance);
    }

    [Fact]
    public async Task HandleAsync_WhenPaymentDoesNotExist_ShouldThrow()
    {
        var (payment, _, service) = CreateScenario();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.HandleAsync(Guid.NewGuid(), true, "Unknown payment."));
    }
}
