namespace PayLink.Application.Notifications;

public interface IPaymentNotificationService
{
    Task NotifyPaymentFailedAsync(
        Guid paymentId,
        string reference,
        string reason);
}