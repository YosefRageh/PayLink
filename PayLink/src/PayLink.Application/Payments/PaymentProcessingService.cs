using PayLink.Domain.Entities;
using PayLink.Domain.Enums;
using PayLink.Application.Wallets;
using PayLink.Application.Notifications;

namespace PayLink.Application.Payments;

public sealed class PaymentProcessingService
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly IWalletRepository _walletRepository;
    private readonly IBillerGatewayResolver _billerGatewayResolver;
    private readonly IPaymentNotificationService? _notificationService;

    public PaymentProcessingService(
        IPaymentRepository paymentRepository,
        IWalletRepository walletRepository,
        IBillerGatewayResolver billerGatewayResolver,
        IPaymentNotificationService? notificationService = null)
    {
        _paymentRepository = paymentRepository;
        _walletRepository = walletRepository;
        _billerGatewayResolver = billerGatewayResolver;
        _notificationService = notificationService;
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

        _paymentRepository.Add(payment);

        await _paymentRepository.SaveChangesAsync();

        payment.TransitionTo(PaymentStatus.SentToBiller);
        await _paymentRepository.SaveChangesAsync();

        BillerResult result;

        try
        {
            result = await billerGateway.SendAsync(payment);
        }
        catch (Exception)
        {
            payment.TransitionTo(PaymentStatus.Unknown);
            await _paymentRepository.SaveChangesAsync();
            return payment;
        }

        switch (result.Outcome)
        {
            case BillerOutcome.Success:
                wallet.CaptureFunds(payment.Total, payment.Id);
                payment.TransitionTo(PaymentStatus.Completed);
                break;

            case BillerOutcome.Failed:
                wallet.ReleaseFunds(payment.Total, payment.Id);
                payment.TransitionTo(PaymentStatus.Failed);
                break;

            default:
                payment.TransitionTo(PaymentStatus.Unknown);
                break;
        }

        await _paymentRepository.SaveChangesAsync();

        if (result.Outcome == BillerOutcome.Failed &&
            _notificationService is not null)
        {
            await _notificationService.NotifyPaymentFailedAsync(
                payment.Id,
                payment.Reference,
                result.Message ?? "Payment was rejected by the biller.");
        }

        return payment;
    }

    private static void EnsureSameRequest(
        Payment existing,
        CreatePaymentCommand command)
    {
        var sameRequest =
            existing.BillerServiceId == command.BillerServiceId &&
            existing.Amount == command.Amount &&
            existing.Fee == command.Fee;

        if (!sameRequest)
        {
            throw new InvalidOperationException(
                "The idempotency key has already been used with different payment data.");
        }
    }
}