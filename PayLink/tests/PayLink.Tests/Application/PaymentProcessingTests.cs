using PayLink.Application.Payments;
using PayLink.Application.Wallets;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;

namespace PayLink.Tests.Application;

public class PaymentProcessingTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid WalletId = Guid.NewGuid();
    private static readonly Guid BillerServiceId = Guid.NewGuid();

    private static CreatePaymentCommand CreateCommand(
        string key = "PROCESS-001",
        decimal amount = 100m,
        decimal fee = 2.50m)
    {
        return new CreatePaymentCommand(
            Guid.NewGuid(),
            "PAY-2026-0001",
            key,
            WalletId,
            BillerServiceId,
            amount,
            fee);
    }

    private static Wallet CreateFundedWallet(decimal balance = 500m)
    {
        var wallet = new Wallet(WalletId, UserId);
        wallet.Deposit(balance, Guid.NewGuid());
        return wallet;
    }

    private sealed class FakePaymentRepository : IPaymentRepository
    {
        private readonly Dictionary<(Guid WalletId, string Key), Payment>
            _payments = new();

        public Payment? FindByIdempotencyKey(
            Guid walletId,
            string idempotencyKey)
        {
            _payments.TryGetValue((walletId, idempotencyKey), out var payment);
            return payment;
        }

        public Task<Payment?> GetByIdAsync(Guid paymentId)
        {
            var payment = _payments.Values
                .FirstOrDefault(item => item.Id == paymentId);

            return Task.FromResult(payment);
        }

        public bool TryAdd(Payment payment)
        {
            return _payments.TryAdd(
                (payment.WalletId, payment.IdempotencyKey), payment);
        }

        public void Add(Payment payment)
        {
            if (!TryAdd(payment))
                throw new InvalidOperationException(
                    "Payment already exists.");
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
            return Task.FromResult(
                walletId == _wallet.Id ? _wallet : null);
        }

        public Task SaveChangesAsync() => Task.CompletedTask;
    }

    private sealed class FakeBillerGateway : IBillerGateway
    {
        private readonly BillerResult _result;
        private readonly bool _throwException;

        public int Calls { get; private set; }

        public FakeBillerGateway(
            BillerOutcome outcome,
            bool throwException = false)
        {
            _result = new BillerResult(outcome);
            _throwException = throwException;
        }

        public Task<BillerResult> SendAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            Calls++;
            cancellationToken.ThrowIfCancellationRequested();

            if (_throwException)
                throw new TimeoutException("Biller request timed out.");

            return Task.FromResult(_result);
        }
    }

    private sealed class SlowBillerGateway : IBillerGateway
    {
        public int Calls { get; private set; }

        public async Task<BillerResult> SendAsync(
            Payment payment,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new BillerResult(BillerOutcome.Unknown);
        }
    }
    private sealed class FakeBillerGatewayResolver : IBillerGatewayResolver
    {
        private readonly Guid _billerServiceId;
        private readonly IBillerGateway _gateway;

        public FakeBillerGatewayResolver(
            Guid billerServiceId,
            IBillerGateway gateway)
        {
            _billerServiceId = billerServiceId;
            _gateway = gateway;
        }

        public IBillerGateway Resolve(Guid billerServiceId)
        {
            if (billerServiceId != _billerServiceId)
                throw new InvalidOperationException(
                    "No fake gateway is registered for this biller.");

            return _gateway;
        }
    }

    [Fact]
    public async Task ProcessAsync_WhenBillerSucceeds_ShouldCompletePaymentAndCaptureFunds()
    {
        var wallet = CreateFundedWallet();
        var gateway = new FakeBillerGateway(BillerOutcome.Success);

        var service = new PaymentProcessingService(
            new FakePaymentRepository(),
            new FakeWalletRepository(wallet),
            new FakeBillerGatewayResolver(BillerServiceId, gateway));

        var payment = await service.ProcessAsync(CreateCommand());

        Assert.Equal(PaymentStatus.Completed, payment.Status);
        Assert.Equal(397.50m, wallet.AvailableBalance);
        Assert.Equal(0m, wallet.HeldBalance);
        Assert.Equal(1, gateway.Calls);
    }

    [Fact]
    public async Task ProcessAsync_WhenBillerFails_ShouldReleaseHeldFunds()
    {
        var wallet = CreateFundedWallet();
        var gateway = new FakeBillerGateway(BillerOutcome.Failed);

        var service = new PaymentProcessingService(
            new FakePaymentRepository(),
            new FakeWalletRepository(wallet),
            new FakeBillerGatewayResolver(BillerServiceId, gateway));

        var payment = await service.ProcessAsync(CreateCommand());

        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Equal(500m, wallet.AvailableBalance);
        Assert.Equal(0m, wallet.HeldBalance);
    }

    [Fact]
    public async Task ProcessAsync_WhenBillerOutcomeIsUnknown_ShouldKeepFundsHeld()
    {
        var wallet = CreateFundedWallet();
        var gateway = new FakeBillerGateway(BillerOutcome.Unknown);

        var service = new PaymentProcessingService(
            new FakePaymentRepository(),
            new FakeWalletRepository(wallet),
            new FakeBillerGatewayResolver(BillerServiceId, gateway));

        var payment = await service.ProcessAsync(CreateCommand());

        Assert.Equal(PaymentStatus.Unknown, payment.Status);
        Assert.Equal(397.50m, wallet.AvailableBalance);
        Assert.Equal(102.50m, wallet.HeldBalance);
    }

    [Fact]
    public async Task ProcessAsync_WhenBillerThrowsException_ShouldMarkPaymentUnknown()
    {
        var wallet = CreateFundedWallet();
        var gateway = new FakeBillerGateway(
            BillerOutcome.Unknown,
            throwException: true);

        var service = new PaymentProcessingService(
            new FakePaymentRepository(),
            new FakeWalletRepository(wallet),
            new FakeBillerGatewayResolver(BillerServiceId, gateway));

        var payment = await service.ProcessAsync(CreateCommand());

        Assert.Equal(PaymentStatus.Unknown, payment.Status);
        Assert.Equal(397.50m, wallet.AvailableBalance);
        Assert.Equal(102.50m, wallet.HeldBalance);
    }

    [Fact]
    public async Task ProcessAsync_WhenBillerTimesOut_ShouldKeepFundsHeldAndMarkUnknown()
    {
        var wallet = CreateFundedWallet();
        var gateway = new SlowBillerGateway();

        var service = new PaymentProcessingService(
            new FakePaymentRepository(),
            new FakeWalletRepository(wallet),
            new FakeBillerGatewayResolver(BillerServiceId, gateway),
            retryPolicy: new PayLink.Application.Common.BillerRetryPolicy(
                TimeSpan.FromMilliseconds(25)));

        var payment = await service.ProcessAsync(CreateCommand());

        Assert.Equal(PaymentStatus.Unknown, payment.Status);
        Assert.Equal(397.50m, wallet.AvailableBalance);
        Assert.Equal(102.50m, wallet.HeldBalance);
        Assert.Equal(1, gateway.Calls);
    }
    [Fact]
    public async Task ProcessAsync_WithInsufficientBalance_ShouldThrowWithoutCallingBiller()
    {
        var wallet = CreateFundedWallet(50m);
        var gateway = new FakeBillerGateway(BillerOutcome.Success);

        var service = new PaymentProcessingService(
            new FakePaymentRepository(),
            new FakeWalletRepository(wallet),
            new FakeBillerGatewayResolver(BillerServiceId, gateway));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ProcessAsync(CreateCommand()));

        Assert.Equal(50m, wallet.AvailableBalance);
        Assert.Equal(0m, wallet.HeldBalance);
        Assert.Equal(0, gateway.Calls);
    }

    [Fact]
    public async Task ProcessAsync_WithSameIdempotencyKey_ShouldReturnExistingPayment()
    {
        var wallet = CreateFundedWallet();
        var gateway = new FakeBillerGateway(BillerOutcome.Success);

        var service = new PaymentProcessingService(
            new FakePaymentRepository(),
            new FakeWalletRepository(wallet),
            new FakeBillerGatewayResolver(BillerServiceId, gateway));

        var command = CreateCommand();

        var firstPayment = await service.ProcessAsync(command);
        var secondPayment = await service.ProcessAsync(command);

        Assert.Same(firstPayment, secondPayment);
        Assert.Equal(PaymentStatus.Completed, secondPayment.Status);
        Assert.Equal(1, gateway.Calls);
        Assert.Equal(397.50m, wallet.AvailableBalance);
    }
}
