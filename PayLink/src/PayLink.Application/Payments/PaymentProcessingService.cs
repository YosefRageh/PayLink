using PayLink.Application.Common;
using PayLink.Application.Notifications;
using PayLink.Application.Wallets;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;

namespace PayLink.Application.Payments;

public sealed class PaymentProcessingService
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly IWalletRepository _walletRepository;
    private readonly IBillerGatewayResolver _billerGatewayResolver;
    private readonly IPaymentNotificationService? _notificationService;
    private readonly BillerRetryPolicy _retryPolicy;
    private readonly IPaymentRetryScheduleRepository? _retryScheduleRepository;
    private readonly IPaymentNotificationOutbox? _notificationOutbox;

    public PaymentProcessingService(
        IPaymentRepository paymentRepository,
        IWalletRepository walletRepository,
        IBillerGatewayResolver billerGatewayResolver,
        IPaymentNotificationService? notificationService = null,
        BillerRetryPolicy? retryPolicy = null,
        IPaymentRetryScheduleRepository? retryScheduleRepository = null,
        IPaymentNotificationOutbox? notificationOutbox = null)
    {
        _paymentRepository = paymentRepository;
        _walletRepository = walletRepository;
        _billerGatewayResolver = billerGatewayResolver;
        _notificationService = notificationService;
        _retryPolicy = retryPolicy ?? new BillerRetryPolicy();
        _retryScheduleRepository = retryScheduleRepository;
        _notificationOutbox = notificationOutbox;
    }

    public async Task<Payment> ProcessAsync(CreatePaymentCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (string.IsNullOrWhiteSpace(command.IdempotencyKey))
            throw new ArgumentException("Idempotency key is required.");

        var key = command.IdempotencyKey.Trim();

        var existing = _paymentRepository.FindByIdempotencyKey(
            command.WalletId,
            key);

        if (existing is not null)
        {
            EnsureSameRequest(existing, command);
            return existing;
        }

        var payment = new Payment(
            command.PaymentId,
            command.Reference,
            key,
            command.WalletId,
            command.BillerServiceId,
            command.Amount,
            command.Fee);

        var wallet = await _walletRepository.GetByIdAsync(command.WalletId);

        if (wallet is null)
            throw new InvalidOperationException("Wallet was not found.");

        var billerGateway = _billerGatewayResolver.Resolve(
            payment.BillerServiceId);

        wallet.HoldFunds(payment.Total, payment.Id);
        payment.TransitionTo(PaymentStatus.FundsHeld);

        if (!_paymentRepository.TryAdd(payment))
        {
            wallet.ReleaseFunds(payment.Total, payment.Id);
            await _paymentRepository.SaveChangesAsync();

            existing = _paymentRepository.FindByIdempotencyKey(
                command.WalletId,
                key);

            if (existing is null)
                throw new InvalidOperationException(
                    "Payment could not be created. Please retry.");

            EnsureSameRequest(existing, command);
            return existing;
        }

        await _paymentRepository.SaveChangesAsync();

        payment.TransitionTo(PaymentStatus.SentToBiller);
        await _paymentRepository.SaveChangesAsync();

        BillerResult result;

        using (var timeout = new CancellationTokenSource(
                   _retryPolicy.RequestTimeout))
        {
            try
            {
                result = await billerGateway.SendAsync(
                    payment,
                    timeout.Token);
            }
            catch (OperationCanceledException)
                when (timeout.IsCancellationRequested)
            {
                return await MarkUnknownAsync(payment);
            }
            catch (Exception)
            {
                return await MarkUnknownAsync(payment);
            }
        }

        switch (result.Outcome)
        {
            case BillerOutcome.Success:
                wallet.CaptureFunds(payment.Total, payment.Id);
                payment.TransitionTo(PaymentStatus.Completed);

                if (_notificationOutbox is not null)
                {
                    _notificationOutbox.AddPaymentCompleted(
                        payment.Id,
                        payment.Reference);
                }
                break;

            case BillerOutcome.Failed:
                wallet.ReleaseFunds(payment.Total, payment.Id);
                payment.TransitionTo(PaymentStatus.Failed);

                if (_notificationOutbox is not null)
                {
                    _notificationOutbox.AddPaymentFailed(
                        payment.Id,
                        payment.Reference,
                        result.Message ?? "Payment was rejected by the biller.");
                }
                break;

            case BillerOutcome.Unknown:
                return await MarkUnknownAsync(payment);

            default:
                throw new InvalidOperationException(
                    "Unsupported biller outcome.");
        }

        // Payment, wallet ledger entries and outbox event
        // are persisted through the same scoped DbContext.
        await _paymentRepository.SaveChangesAsync();

        if (_notificationOutbox is null)
        {
            await NotifyDirectlyAsync(payment, result.Message);
        }

        return payment;
    }

    private async Task<Payment> MarkUnknownAsync(Payment payment)
    {
        var nowUtc = DateTimeOffset.UtcNow;
        var retryTimes = _retryPolicy.GetRetrySchedule(nowUtc);

        payment.TransitionTo(PaymentStatus.Unknown);

        if (_retryScheduleRepository is not null)
        {
            var existingSchedule =
                await _retryScheduleRepository.GetByPaymentIdAsync(payment.Id);

            if (existingSchedule is null)
            {
                var retrySchedule = PaymentRetrySchedule.Create(
                    payment.Id,
                    retryTimes[0],
                    nowUtc);

                _retryScheduleRepository.Add(retrySchedule);
            }
        }

        if (_notificationOutbox is not null)
        {
            _notificationOutbox.AddPaymentPending(
                payment.Id,
                payment.Reference,
                retryTimes);
        }

        // Payment status, retry schedule and notification event
        // are saved together through the same scoped DbContext.
        await _paymentRepository.SaveChangesAsync();

        if (_notificationOutbox is null)
        {
            try
            {
                await _notificationService?.NotifyPaymentPendingAsync(
                    payment.Id,
                    payment.Reference,
                    retryTimes)!;
            }
            catch (Exception)
            {
                // Notification failures must not change payment state.
            }
        }

        return payment;
    }

    private async Task NotifyDirectlyAsync(
        Payment payment,
        string? message)
    {
        if (_notificationService is null)
            return;

        try
        {
            if (payment.Status == PaymentStatus.Completed)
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
                    message ?? "Payment was rejected by the biller.");
            }
        }
        catch (Exception)
        {
            // Notification failures must not reverse finalized payments.
        }
    }

    private static void EnsureSameRequest(
        Payment existing,
        CreatePaymentCommand command)
    {
        var sameRequest =
            existing.BillerServiceId == command.BillerServiceId &&
            existing.Amount == command.Amount;

        if (!sameRequest)
        {
            throw new InvalidOperationException(
                "The idempotency key has already been used with different payment data.");
        }
    }
}
