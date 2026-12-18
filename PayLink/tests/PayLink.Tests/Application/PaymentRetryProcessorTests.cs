using PayLink.Application.Common;
using PayLink.Application.Payments;
using PayLink.Application.Wallets;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;

namespace PayLink.Tests.Application;

public class PaymentRetryProcessorTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid WalletId = Guid.NewGuid();
    private static readonly Guid BillerServiceId = Guid.NewGuid();

    private sealed class FakePaymentRepository : IPaymentRepository
    {
        private readonly Payment _payment;

        public FakePaymentRepository(Payment payment)
        {
            _payment = payment;
        }

        public Payment? FindByIdempotencyKey(
            Guid walletId,
            string idempotencyKey)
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
            IReadOnlyList<Payment> payments =
                _payment.BillerServiceId == billerServiceId &&
                _payment.Status == status
                    ? new[] { _payment }
                    : Array.Empty<Payment>();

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

    private sealed class FakeRetryScheduleRepository
        : IPaymentRetryScheduleRepository
    {
        private readonly List<PaymentRetrySchedule> _schedules = new();

        public FakeRetryScheduleRepository(PaymentRetrySchedule schedule)
        {
            _schedules.Add(schedule);
        }

        public Task<PaymentRetrySchedule?> GetByPaymentIdAsync(
            Guid paymentId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(
                _schedules.SingleOrDefault(
                    schedule => schedule.PaymentId == paymentId));
        }

        public Task<IReadOnlyList<PaymentRetrySchedule>> GetDueSchedulesAsync(
            DateTimeOffset nowUtc,
            int batchSize,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<PaymentRetrySchedule> schedules = _schedules
                .Where(schedule =>
                    schedule.IsActive &&
                    schedule.NextRetryAtUtc <= nowUtc)
                .OrderBy(schedule => schedule.NextRetryAtUtc)
                .Take(batchSize)
                .ToList();

            return Task.FromResult(schedules);
        }

        public void Add(PaymentRetrySchedule schedule)
        {
            _schedules.Add(schedule);
        }

        public Task SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }

    private sealed class FakeBillerGateway : IBillerGateway
    {
        private readonly BillerResult _statusResult;

        public int StatusQueryCalls { get; private set; }
        public int SendCalls { get; private set; }

        public FakeBillerGateway(BillerOutcome outcome)
        {
            _statusResult = new BillerResult(
                outcome,
                "Fake biller status response.");
        }

        public Task<BillerResult> SendAsync(
            Payment payment,
            CancellationToken cancellationToken = default)
        {
            SendCalls++;

            return Task.FromResult(
                new BillerResult(BillerOutcome.Unknown));
        }

        public Task<BillerResult> QueryStatusAsync(
            Payment payment,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            StatusQueryCalls++;

            return Task.FromResult(_statusResult);
        }
    }

    private sealed class FakeBillerGatewayResolver
        : IBillerGatewayResolver
    {
        private readonly IBillerGateway _gateway;

        public FakeBillerGatewayResolver(IBillerGateway gateway)
        {
            _gateway = gateway;
        }

        public IBillerGateway Resolve(Guid billerServiceId)
        {
            if (billerServiceId != BillerServiceId)
            {
                throw new InvalidOperationException(
                    "Unexpected biller service ID.");
            }

            return _gateway;
        }
    }

    private sealed class Scenario
    {
        public required Payment Payment { get; init; }
        public required Wallet Wallet { get; init; }
        public required PaymentRetrySchedule Schedule { get; init; }
        public required FakeBillerGateway Gateway { get; init; }
        public required PaymentRetryProcessor Processor { get; init; }
    }

    private static Scenario CreateScenario(
        BillerOutcome outcome,
        bool exhaustPreviousRetries = false)
    {
        var createdAtUtc = exhaustPreviousRetries
            ? DateTimeOffset.UtcNow.AddMinutes(-20)
            : DateTimeOffset.UtcNow.AddMinutes(-2);

        var payment = new Payment(
            Guid.NewGuid(),
            "PAY-RETRY-001",
            $"RETRY-{Guid.NewGuid():N}",
            WalletId,
            BillerServiceId,
            100m,
            2.50m);

        var wallet = new Wallet(WalletId, UserId);
        wallet.Deposit(500m, Guid.NewGuid());
        wallet.HoldFunds(payment.Total, payment.Id);

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Unknown);

        var schedule = PaymentRetrySchedule.Create(
            payment.Id,
            createdAtUtc.AddMinutes(1),
            createdAtUtc);

        if (exhaustPreviousRetries)
        {
            schedule.RecordAttempt(
                createdAtUtc.AddMinutes(1),
                "Still pending.",
                createdAtUtc.AddMinutes(5));

            schedule.RecordAttempt(
                createdAtUtc.AddMinutes(5),
                "Still pending.",
                createdAtUtc.AddMinutes(15));
        }

        var paymentRepository = new FakePaymentRepository(payment);
        var walletRepository = new FakeWalletRepository(wallet);
        var scheduleRepository =
            new FakeRetryScheduleRepository(schedule);

        var gateway = new FakeBillerGateway(outcome);

        var resolver = new FakeBillerGatewayResolver(gateway);

        var processor = new PaymentRetryProcessor(
            scheduleRepository,
            paymentRepository,
            walletRepository,
            resolver,
            new BillerRetryPolicy());

        return new Scenario
        {
            Payment = payment,
            Wallet = wallet,
            Schedule = schedule,
            Gateway = gateway,
            Processor = processor
        };
    }

    [Fact]
    public async Task ProcessDueSchedules_WhenBillerConfirmsSuccess_ShouldCompleteAndCaptureFunds()
    {
        var scenario = CreateScenario(BillerOutcome.Success);

        await scenario.Processor.ProcessDueSchedulesAsync();

        Assert.Equal(PaymentStatus.Completed, scenario.Payment.Status);
        Assert.Equal(397.50m, scenario.Wallet.AvailableBalance);
        Assert.Equal(0m, scenario.Wallet.HeldBalance);
        Assert.False(scenario.Schedule.IsActive);

        Assert.Equal(1, scenario.Gateway.StatusQueryCalls);
        Assert.Equal(0, scenario.Gateway.SendCalls);
    }

    [Fact]
    public async Task ProcessDueSchedules_WhenBillerConfirmsFailure_ShouldFailAndReleaseFunds()
    {
        var scenario = CreateScenario(BillerOutcome.Failed);

        await scenario.Processor.ProcessDueSchedulesAsync();

        Assert.Equal(PaymentStatus.Failed, scenario.Payment.Status);
        Assert.Equal(500m, scenario.Wallet.AvailableBalance);
        Assert.Equal(0m, scenario.Wallet.HeldBalance);
        Assert.False(scenario.Schedule.IsActive);

        Assert.Equal(1, scenario.Gateway.StatusQueryCalls);
        Assert.Equal(0, scenario.Gateway.SendCalls);
    }

    [Fact]
    public async Task ProcessDueSchedules_WhenStatusRemainsUnknown_ShouldScheduleNextAttempt()
    {
        var scenario = CreateScenario(BillerOutcome.Unknown);

        await scenario.Processor.ProcessDueSchedulesAsync();

        Assert.Equal(PaymentStatus.Unknown, scenario.Payment.Status);
        Assert.Equal(397.50m, scenario.Wallet.AvailableBalance);
        Assert.Equal(102.50m, scenario.Wallet.HeldBalance);

        Assert.Equal(1, scenario.Schedule.RetryCount);
        Assert.Equal(
            scenario.Schedule.CreatedAtUtc.AddMinutes(5),
            scenario.Schedule.NextRetryAtUtc);

        Assert.True(scenario.Schedule.IsActive);
        Assert.Equal(1, scenario.Gateway.StatusQueryCalls);
        Assert.Equal(0, scenario.Gateway.SendCalls);
    }

    [Fact]
    public async Task ProcessDueSchedules_WhenAllRetriesAreExhausted_ShouldDeactivateWithoutRefund()
    {
        var scenario = CreateScenario(
            BillerOutcome.Unknown,
            exhaustPreviousRetries: true);

        await scenario.Processor.ProcessDueSchedulesAsync();

        Assert.Equal(PaymentStatus.Unknown, scenario.Payment.Status);

        Assert.Equal(397.50m, scenario.Wallet.AvailableBalance);
        Assert.Equal(102.50m, scenario.Wallet.HeldBalance);

        Assert.Equal(3, scenario.Schedule.RetryCount);
        Assert.False(scenario.Schedule.IsActive);

        Assert.Equal(1, scenario.Gateway.StatusQueryCalls);
        Assert.Equal(0, scenario.Gateway.SendCalls);
    }
}
