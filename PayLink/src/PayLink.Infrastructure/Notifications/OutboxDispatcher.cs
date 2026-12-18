using System.Text.Json;
using PayLink.Application.Notifications;

namespace PayLink.Infrastructure.Notifications;

public sealed class OutboxDispatcher
{
    private const int BatchSize = 50;
    private const int MaxAttempts = 3;

    private static readonly TimeSpan[] RetryDelays =
    {
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15)
    };

    private readonly IOutboxMessageRepository _repository;
    private readonly IPaymentNotificationService _notificationService;

    public OutboxDispatcher(
        IOutboxMessageRepository repository,
        IPaymentNotificationService notificationService)
    {
        _repository = repository;
        _notificationService = notificationService;
    }

    public async Task ProcessPendingMessagesAsync(
        CancellationToken cancellationToken = default)
    {
        var messages = await _repository.GetDueMessagesAsync(
            DateTimeOffset.UtcNow,
            BatchSize,
            cancellationToken);

        foreach (var message in messages)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var notificationEvent =
                    JsonSerializer.Deserialize<PaymentNotificationEvent>(
                        message.Payload);

                if (notificationEvent is null)
                {
                    throw new InvalidOperationException(
                        "Outbox event payload is invalid.");
                }

                switch (message.EventType)
                {
                    case PaymentNotificationEventTypes.Completed:
                        await _notificationService.NotifyPaymentCompletedAsync(
                            notificationEvent.PaymentId,
                            notificationEvent.Reference);
                        break;

                    case PaymentNotificationEventTypes.Failed:
                        await _notificationService.NotifyPaymentFailedAsync(
                            notificationEvent.PaymentId,
                            notificationEvent.Reference,
                            notificationEvent.Reason
                                ?? "Payment failed.");
                        break;

                    case PaymentNotificationEventTypes.Pending:
                        await _notificationService.NotifyPaymentPendingAsync(
                            notificationEvent.PaymentId,
                            notificationEvent.Reference,
                            notificationEvent.RetryAtUtc
                                ?? Array.Empty<DateTimeOffset>());
                        break;

                    default:
                        throw new InvalidOperationException(
                            $"Unsupported outbox event type: {message.EventType}");
                }

                message.MarkProcessed(DateTimeOffset.UtcNow);

                await _repository.SaveChangesAsync(cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                var delayIndex = Math.Min(
                    message.AttemptCount,
                    RetryDelays.Length - 1);

                message.RecordFailure(
                    exception.Message,
                    DateTimeOffset.UtcNow,
                    MaxAttempts,
                    RetryDelays[delayIndex]);

                await _repository.SaveChangesAsync(cancellationToken);
            }
        }
    }
}
