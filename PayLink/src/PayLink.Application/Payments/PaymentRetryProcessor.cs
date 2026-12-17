using PayLink.Application.Common;
using PayLink.Application.Notifications;
using PayLink.Application.Wallets;
using PayLink.Domain.Entities;
using PayLink.Domain.Enums;

namespace PayLink.Application.Payments;

public sealed class PaymentRetryProcessor
{
    private const int BatchSize = 50;

    private readonly IPaymentRetryScheduleRepository _scheduleRepository;
    private readonly IPaymentRepository _paymentRepository;
    private readonly IWalletRepository _walletRepository;
    private readonly IBillerGatewayResolver _gatewayResolver;
    private readonly IPaymentNotificationService? _notificationService;
    private readonly IPaymentNotificationOutbox? _notificationOutbox;
    private readonly BillerRetryPolicy _retryPolicy;

    public PaymentRetryProcessor(
        IPaymentRetryScheduleRepository scheduleRepository,
        IPaymentRepository paymentRepository,
        IWalletRepository walletRepository,
        IBillerGatewayResolver gatewayResolver,
        BillerRetryPolicy retryPolicy,
        IPaymentNotificationService? notificationService = null,
        IPaymentNotificationOutbox? notificationOutbox = null)
    {
        _scheduleRepository = scheduleRepository;
        _paymentRepository = paymentRepository;
        _walletRepository = walletRepository;
        _gatewayResolver = gatewayResolver;
        _retryPolicy = retryPolicy;
        _notificationService = notificationService;
        _notificationOutbox = notificationOutbox;
    }

    public async Task ProcessDueSchedulesAsync(
        CancellationToken cancellationToken = default)
    {
        var schedules = await _scheduleRepository.GetDueSchedulesAsync(
            DateTimeOffset.UtcNow,
            BatchSize,
            cancellationToken);

        foreach (var schedule in schedules)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await ProcessScheduleAsync(schedule, cancellationToken);
        }
    }

    private async Task ProcessScheduleAsync(
        PaymentRetrySchedule schedule,
        CancellationToken cancellationToken)
    {
        var payment = await _paymentRepository.GetByIdAsync(
            schedule.PaymentId);

        if (payment is null || payment.Status != PaymentStatus.Unknown)
        {
            schedule.Deactivate();
            await _paymentRepository.SaveChangesAsync();
            return;
        }

        BillerResult result;

        try
        {
            var gateway = _gatewayResolver.Resolve(payment.BillerServiceId);

            using var timeout =
                CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken);

            timeout.CancelAfter(_retryPolicy.RequestTimeout);

            result = await gateway.QueryStatusAsync(
                payment,
                timeout.Token);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            result = new BillerResult(
                BillerOutcome.Unknown,
                "Biller status query timed out.");
        }
        catch (Exception exception)
        {
            result = new BillerResult(
                BillerOutcome.Unknown,
                $"Biller status query failed: {exception.GetType().Name}");
        }

        switch (result.Outcome)
        {
            case BillerOutcome.Success:
                await CompletePaymentAsync(payment, schedule);
                break;

            case BillerOutcome.Failed:
                await FailPaymentAsync(
                    payment,
                    schedule,
                    result.Message);
                break;

            case BillerOutcome.Unknown:
                await ScheduleNextAttemptAsync(
                    schedule,
                    result.Message);
                break;

            default:
                throw new InvalidOperationException(
                    "Unsupported biller status outcome.");
        }
    }

    private async Task CompletePaymentAsync(
        Payment payment,
        PaymentRetrySchedule schedule)
    {
        var wallet = await _walletRepository.GetByIdAsync(payment.WalletId);

        if (wallet is null)
            throw new InvalidOperationException("Wallet was not found.");

        wallet.CaptureFunds(payment.Total, payment.Id);
        payment.TransitionTo(PaymentStatus.Completed);
        schedule.Deactivate();

        if (_notificationOutbox is not null)
        {
            _notificationOutbox.AddPaymentCompleted(
                payment.Id,
                payment.Reference);
        }

        await _paymentRepository.SaveChangesAsync();

        if (_notificationOutbox is null &&
            _notificationService is not null)
        {
            try
            {
                await _notificationService.NotifyPaymentCompletedAsync(
                    payment.Id,
                    payment.Reference);
            }
            catch (Exception)
            {
                // Notification failure must not reverse a completed payment.
            }
        }
    }

    private async Task FailPaymentAsync(
        Payment payment,
        PaymentRetrySchedule schedule,
        string? message)
    {
        var wallet = await _walletRepository.GetByIdAsync(payment.WalletId);

        if (wallet is null)
            throw new InvalidOperationException("Wallet was not found.");

        wallet.ReleaseFunds(payment.Total, payment.Id);
        payment.TransitionTo(PaymentStatus.Failed);
        schedule.Deactivate();

        var failureReason = message ??
            "The biller reported that the payment failed.";

        if (_notificationOutbox is not null)
        {
            _notificationOutbox.AddPaymentFailed(
                payment.Id,
                payment.Reference,
                failureReason);
        }

        await _paymentRepository.SaveChangesAsync();

        if (_notificationOutbox is null &&
            _notificationService is not null)
        {
            try
            {
                await _notificationService.NotifyPaymentFailedAsync(
                    payment.Id,
                    payment.Reference,
                    failureReason);
            }
            catch (Exception)
            {
                // Notification failure must not reverse a failed payment.
            }
        }
    }

    private async Task ScheduleNextAttemptAsync(
        PaymentRetrySchedule schedule,
        string? message)
    {
        var nowUtc = DateTimeOffset.UtcNow;
        var nextRetryCount = schedule.RetryCount + 1;

        DateTimeOffset? nextRetryAtUtc = null;

        if (nextRetryCount < _retryPolicy.MaxRetries)
        {
            var scheduledRetryAtUtc = schedule.CreatedAtUtc.Add(
                _retryPolicy.GetDelay(nextRetryCount + 1));

            nextRetryAtUtc = scheduledRetryAtUtc > nowUtc
                ? scheduledRetryAtUtc
                : nowUtc.AddSeconds(1);
        }

        var resultMessage = string.IsNullOrWhiteSpace(message)
            ? "Biller status is still unknown."
            : message;

        if (resultMessage.Length > 500)
            resultMessage = resultMessage[..500];

        schedule.RecordAttempt(
            nowUtc,
            resultMessage,
            nextRetryAtUtc);

        await _paymentRepository.SaveChangesAsync();
    }
}
