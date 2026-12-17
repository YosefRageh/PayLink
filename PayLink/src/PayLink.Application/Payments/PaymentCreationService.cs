
using PayLink.Domain.Entities;

namespace PayLink.Application.Payments;

public sealed class PaymentCreationService
{
    private readonly IPaymentRepository _paymentRepository;

    public PaymentCreationService(IPaymentRepository paymentRepository)
    {
        _paymentRepository = paymentRepository;
    }

    public Payment CreatePayment(CreatePaymentCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (string.IsNullOrWhiteSpace(command.IdempotencyKey))
            throw new ArgumentException(
                "Idempotency key is required.",
                nameof(command));

        var normalizedCommand = command with
        {
            IdempotencyKey = command.IdempotencyKey.Trim()
        };

        var existingPayment = _paymentRepository.FindByIdempotencyKey(
            normalizedCommand.WalletId,
            normalizedCommand.IdempotencyKey);

        if (existingPayment is not null)
        {
            EnsureSameRequest(existingPayment, normalizedCommand);
            return existingPayment;
        }

        var payment = new Payment(
            normalizedCommand.PaymentId,
            normalizedCommand.Reference,
            normalizedCommand.IdempotencyKey,
            normalizedCommand.WalletId,
            normalizedCommand.BillerServiceId,
            normalizedCommand.Amount,
            normalizedCommand.Fee);

        if (_paymentRepository.TryAdd(payment))
            return payment;

        existingPayment = _paymentRepository.FindByIdempotencyKey(
            normalizedCommand.WalletId,
            normalizedCommand.IdempotencyKey);

        if (existingPayment is null)
            throw new InvalidOperationException(
                "Payment could not be created. Please retry.");

        EnsureSameRequest(existingPayment, normalizedCommand);
        return existingPayment;
    }

    private static void EnsureSameRequest(
        Payment existingPayment,
        CreatePaymentCommand command)
    {
        var sameRequest =
            existingPayment.BillerServiceId == command.BillerServiceId &&
            existingPayment.Amount == command.Amount &&
            existingPayment.Fee == command.Fee;

        if (!sameRequest)
        {
            throw new InvalidOperationException(
                "The idempotency key has already been used with different payment data.");
        }
    }
}
