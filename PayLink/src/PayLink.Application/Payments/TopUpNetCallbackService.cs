using PayLink.Application.Notifications;
using PayLink.Application.Wallets;
using PayLink.Domain.Constants;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;

namespace PayLink.Application.Payments;

public sealed class TopUpNetCallbackService
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly IWalletRepository _walletRepository;
    private readonly IPaymentNotificationService? _notificationService;
    private readonly IPaymentRetryScheduleRepository? _retryScheduleRepository;
    private readonly IPaymentNotificationOutbox? _notificationOutbox;

    public TopUpNetCallbackService(
        IPaymentRepository paymentRepository,
        IWalletRepository walletRepository,
        IPaymentNotificationService? notificationService = null,
        IPaymentRetryScheduleRepository? retryScheduleRepository = null,
        IPaymentNotificationOutbox? notificationOutbox = null)
    {
        _paymentRepository = paymentRepository;
        _walletRepository = walletRepository;
        _notificationService = notificationService;
        _retryScheduleRepository = retryScheduleRepository;
        _notificationOutbox = notificationOutbox;
    }

    public async Task<Payment> HandleAsync(
        Guid paymentId,
        bool succeeded,
        string? message)
    {
        if (paymentId == Guid.Empty)
            throw new ArgumentException("Payment ID is required.", nameof(paymentId));

        var payment = await _paymentRepository.GetByIdAsync(paymentId);

        if (payment is null)
            throw new InvalidOperationException("Payment was not found.");

        if (payment.BillerServiceId != BillerServiceIds.TopUpNet)
            throw new InvalidOperationException(
                "Payment does not belong to TopUpNet.");

        var targetStatus = succeeded
            ? PaymentStatus.Completed
            : PaymentStatus.Failed;

        if (payment.Status == targetStatus)
        {
            await DeactivateRetryScheduleAsync(payment.Id);
            await _paymentRepository.SaveChangesAsync();
            return payment;
        }

        if (payment.Status != PaymentStatus.Unknown)
            throw new InvalidOperationException(
                $"Callback cannot be applied while payment status is {payment.Status}.");

        var wallet = await _walletRepository.GetByIdAsync(payment.WalletId);

        if (wallet is null)
            throw new InvalidOperationException("Wallet was not found.");

        if (succeeded)
        {
            wallet.CaptureFunds(payment.Total, payment.Id);
            payment.TransitionTo(PaymentStatus.Completed);
        }
        else
        {
            wallet.ReleaseFunds(payment.Total, payment.Id);
            payment.TransitionTo(PaymentStatus.Failed);
        }

        await DeactivateRetryScheduleAsync(payment.Id);

        if (_notificationOutbox is not null)
        {
            if (succeeded)
            {
                _notificationOutbox.AddPaymentCompleted(
                    payment.Id,
                    payment.Reference);
            }
            else
            {
                _notificationOutbox.AddPaymentFailed(
                    payment.Id,
                    payment.Reference,
                    message ?? "TopUpNet reported that the payment failed.");
            }
        }

        // Payment, wallet ledger entries, retry deactivation
        // and notification event share the same DbContext save.
        await _paymentRepository.SaveChangesAsync();

        if (_notificationOutbox is null &&
            _notificationService is not null)
        {
            try
            {
                if (succeeded)
                {
                    await _notificationService.NotifyPaymentCompletedAsync(
                        payment.Id,
                        payment.Reference);
                }
                else
                {
                    await _notificationService.NotifyPaymentFailedAsync(
                        payment.Id,
                        payment.Reference,
                        message ?? "TopUpNet reported that the payment failed.");
                }
            }
            catch (Exception)
            {
                // Notification failure must not reverse callback processing.
            }
        }

        return payment;
    }

    private async Task DeactivateRetryScheduleAsync(Guid paymentId)
    {
        if (_retryScheduleRepository is null)
            return;

        var schedule =
            await _retryScheduleRepository.GetByPaymentIdAsync(paymentId);

        schedule?.Deactivate();
    }
}
