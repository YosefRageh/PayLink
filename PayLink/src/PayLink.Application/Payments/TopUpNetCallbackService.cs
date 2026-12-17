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

    public TopUpNetCallbackService(
        IPaymentRepository paymentRepository,
        IWalletRepository walletRepository,
        IPaymentNotificationService? notificationService = null)
    {
        _paymentRepository = paymentRepository;
        _walletRepository = walletRepository;
        _notificationService = notificationService;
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
            return payment;

        if (payment.Status != PaymentStatus.Unknown)
            throw new InvalidOperationException(
                $"Callback cannot be applied while payment status is {payment.Status}.");

        var wallet = await _walletRepository.GetByIdAsync(payment.WalletId);

        if (wallet is null)
            throw new InvalidOperationException("Wallet was not found.");

        if (succeeded)
        {
            wallet.CaptureFunds(payment.Total, payment.Id);
        }
        else
        {
            wallet.ReleaseFunds(payment.Total, payment.Id);
        }

        payment.TransitionTo(targetStatus);
        await _paymentRepository.SaveChangesAsync();

        if (_notificationService is not null)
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
                // A notification failure must not reverse callback processing.
            }
        }

        return payment;
    }
}
