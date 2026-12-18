using System.Text.Json;
using PayLink.Application.Notifications;
using PayLink.Domain.Entities;
using PayLink.Infrastructure.Notifications;

namespace PayLink.Tests.Application;

public class OutboxDispatcherTests
{
    private sealed class FakeOutboxRepository : IOutboxMessageRepository
    {
        private readonly List<OutboxMessage> _messages;

        public int SaveCalls { get; private set; }

        public FakeOutboxRepository(params OutboxMessage[] messages)
        {
            _messages = messages.ToList();
        }

        public void Add(OutboxMessage message)
        {
            _messages.Add(message);
        }

        public Task<IReadOnlyList<OutboxMessage>> GetDueMessagesAsync(
            DateTimeOffset nowUtc,
            int batchSize,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<OutboxMessage> messages = _messages
                .Where(message =>
                    message.ProcessedAtUtc is null &&
                    message.DeadLetteredAtUtc is null &&
                    message.NextAttemptAtUtc <= nowUtc)
                .OrderBy(message => message.CreatedAtUtc)
                .Take(batchSize)
                .ToList();

            return Task.FromResult(messages);
        }

        public Task SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SaveCalls++;

            return Task.CompletedTask;
        }
    }

    private sealed class FakeNotificationService
        : IPaymentNotificationService
    {
        public int CompletedCalls { get; private set; }
        public int FailedCalls { get; private set; }
        public int PendingCalls { get; private set; }

        public bool ShouldFail { get; set; }

        public Task NotifyPaymentFailedAsync(
            Guid paymentId,
            string reference,
            string reason)
        {
            FailedCalls++;

            if (ShouldFail)
                throw new InvalidOperationException("Simulated notification failure.");

            return Task.CompletedTask;
        }

        public Task NotifyPaymentCompletedAsync(
            Guid paymentId,
            string reference)
        {
            CompletedCalls++;

            if (ShouldFail)
                throw new InvalidOperationException("Simulated notification failure.");

            return Task.CompletedTask;
        }

        public Task NotifyPaymentPendingAsync(
            Guid paymentId,
            string reference,
            IReadOnlyList<DateTimeOffset> retryAtUtc)
        {
            PendingCalls++;

            if (ShouldFail)
                throw new InvalidOperationException("Simulated notification failure.");

            return Task.CompletedTask;
        }
    }

    private static OutboxMessage CreateCompletedMessage()
    {
        var notificationEvent = new PaymentNotificationEvent(
            Guid.NewGuid(),
            "PAY-OUTBOX-001",
            null,
            null);

        return OutboxMessage.Create(
            PaymentNotificationEventTypes.Completed,
            JsonSerializer.Serialize(notificationEvent),
            DateTimeOffset.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task Dispatcher_WhenNotificationSucceeds_ShouldMarkMessageProcessed()
    {
        var message = CreateCompletedMessage();
        var repository = new FakeOutboxRepository(message);
        var notificationService = new FakeNotificationService();

        var dispatcher = new OutboxDispatcher(
            repository,
            notificationService);

        await dispatcher.ProcessPendingMessagesAsync();

        Assert.NotNull(message.ProcessedAtUtc);
        Assert.Null(message.DeadLetteredAtUtc);
        Assert.Equal(1, notificationService.CompletedCalls);
        Assert.Equal(1, repository.SaveCalls);
    }

    [Fact]
    public async Task Dispatcher_WhenNotificationFails_ShouldScheduleRetry()
    {
        var message = CreateCompletedMessage();
        var repository = new FakeOutboxRepository(message);

        var notificationService = new FakeNotificationService
        {
            ShouldFail = true
        };

        var dispatcher = new OutboxDispatcher(
            repository,
            notificationService);

        await dispatcher.ProcessPendingMessagesAsync();

        Assert.Null(message.ProcessedAtUtc);
        Assert.Null(message.DeadLetteredAtUtc);
        Assert.Equal(1, message.AttemptCount);
        Assert.NotNull(message.LastError);
        Assert.True(message.NextAttemptAtUtc > DateTimeOffset.UtcNow);
        Assert.Equal(1, notificationService.CompletedCalls);
        Assert.Equal(1, repository.SaveCalls);
    }

    [Fact]
    public void OutboxMessage_AfterMaximumFailures_ShouldMoveToDeadLetter()
    {
        var start = DateTimeOffset.UtcNow;

        var message = OutboxMessage.Create(
            PaymentNotificationEventTypes.Failed,
            "{}",
            start);

        message.RecordFailure(
            "First delivery failure.",
            start.AddMinutes(1),
            3,
            TimeSpan.FromMinutes(1));

        Assert.False(message.IsProcessed || message.IsDeadLetter);
        Assert.Equal(1, message.AttemptCount);

        message.RecordFailure(
            "Second delivery failure.",
            start.AddMinutes(5),
            3,
            TimeSpan.FromMinutes(5));

        Assert.False(message.IsProcessed || message.IsDeadLetter);
        Assert.Equal(2, message.AttemptCount);

        message.RecordFailure(
            "Final delivery failure.",
            start.AddMinutes(15),
            3,
            TimeSpan.FromMinutes(15));

        Assert.True(message.IsDeadLetter);
        Assert.Equal(3, message.AttemptCount);
        Assert.Null(message.ProcessedAtUtc);

        Assert.Throws<InvalidOperationException>(
            () => message.RecordFailure(
                "Another attempt.",
                start.AddMinutes(20),
                3,
                TimeSpan.FromMinutes(15)));
    }
}
