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
}