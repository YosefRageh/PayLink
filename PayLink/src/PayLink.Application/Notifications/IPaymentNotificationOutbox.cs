namespace PayLink.Application.Notifications;

public interface IPaymentNotificationOutbox
{
    void AddPaymentCompleted(Guid paymentId, string reference);

    void AddPaymentFailed(
        Guid paymentId,
        string reference,
        string reason);

    void AddPaymentPending(
        Guid paymentId,
        string reference,
        IReadOnlyList<DateTimeOffset> retryAtUtc);
}

public static class PaymentNotificationEventTypes
{
    public const string Completed = "PaymentCompleted";
    public const string Failed = "PaymentFailed";
    public const string Pending = "PaymentPending";
}

public sealed record PaymentNotificationEvent(
    Guid PaymentId,
    string Reference,
    string? Reason,
    IReadOnlyList<DateTimeOffset>? RetryAtUtc);
