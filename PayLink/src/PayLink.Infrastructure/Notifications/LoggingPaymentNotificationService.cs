using Microsoft.Extensions.Logging;
using PayLink.Application.Notifications;

namespace PayLink.Infrastructure.Notifications;

public sealed class LoggingPaymentNotificationService
    : IPaymentNotificationService
{
    private readonly ILogger<LoggingPaymentNotificationService> _logger;

    public LoggingPaymentNotificationService(
        ILogger<LoggingPaymentNotificationService> logger)
    {
        _logger = logger;
    }

    public Task NotifyPaymentFailedAsync(
        Guid paymentId,
        string reference,
        string reason)
    {
        _logger.LogInformation(
            "Payment failure notification prepared. PaymentId: {PaymentId}, Reference: {Reference}, Reason: {Reason}",
            paymentId,
            reference,
            reason);

        return Task.CompletedTask;
    }

    public Task NotifyPaymentCompletedAsync(
        Guid paymentId,
        string reference)
    {
        _logger.LogInformation(
            "Payment completion notification prepared. PaymentId: {PaymentId}, Reference: {Reference}",
            paymentId,
            reference);

        return Task.CompletedTask;
    }

    public Task NotifyPaymentPendingAsync(
        Guid paymentId,
        string reference,
        IReadOnlyList<DateTimeOffset> retryAtUtc)
    {
        _logger.LogInformation(
            "Payment pending biller confirmation. PaymentId: {PaymentId}, Reference: {Reference}, Retry schedule: {RetrySchedule}",
            paymentId,
            reference,
            string.Join(", ", retryAtUtc));

        return Task.CompletedTask;
    }
}