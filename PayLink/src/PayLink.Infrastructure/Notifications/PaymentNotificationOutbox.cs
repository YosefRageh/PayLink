using System.Text.Json;
using PayLink.Application.Notifications;
using PayLink.Domain.Entities;

namespace PayLink.Infrastructure.Notifications;

public sealed class PaymentNotificationOutbox : IPaymentNotificationOutbox
{
    private readonly IOutboxMessageRepository _repository;

    public PaymentNotificationOutbox(IOutboxMessageRepository repository)
    {
        _repository = repository;
    }

    public void AddPaymentCompleted(Guid paymentId, string reference)
    {
        AddEvent(
            PaymentNotificationEventTypes.Completed,
            new PaymentNotificationEvent(
                paymentId,
                reference,
                null,
                null));
    }

    public void AddPaymentFailed(
        Guid paymentId,
        string reference,
        string reason)
    {
        AddEvent(
            PaymentNotificationEventTypes.Failed,
            new PaymentNotificationEvent(
                paymentId,
                reference,
                reason,
                null));
    }

    public void AddPaymentPending(
        Guid paymentId,
        string reference,
        IReadOnlyList<DateTimeOffset> retryAtUtc)
    {
        AddEvent(
            PaymentNotificationEventTypes.Pending,
            new PaymentNotificationEvent(
                paymentId,
                reference,
                null,
                retryAtUtc));
    }

    private void AddEvent(
        string eventType,
        PaymentNotificationEvent notificationEvent)
    {
        var payload = JsonSerializer.Serialize(notificationEvent);

        var message = OutboxMessage.Create(
            eventType,
            payload,
            DateTimeOffset.UtcNow);

        _repository.Add(message);
    }
}
