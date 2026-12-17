namespace PayLink.Application.Notifications;

public interface IPaymentNotificationService
{
    Task NotifyPaymentFailedAsync(
        Guid paymentId,
        string reference,
        string reason);

    Task NotifyPaymentCompletedAsync(
        Guid paymentId,
        string reference)
        => Task.CompletedTask;

    Task NotifyPaymentPendingAsync(
        Guid paymentId,
        string reference,
        IReadOnlyList<DateTimeOffset> retryAtUtc)
        => Task.CompletedTask;
}