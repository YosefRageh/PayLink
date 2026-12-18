
using System;
using PaymentLifecycleStatus = PayLink.Domain.Enums.PaymentStatus;

namespace PayLink.Domain.Entities;

public class Payment
{
    public const decimal MinimumAmount = 5m;
    public const decimal MaximumAmount = 10_000m;

    public Guid Id { get; private set; }

    public string Reference { get; private set; } = string.Empty;

    public string IdempotencyKey { get; private set; } = string.Empty;

    public Guid WalletId { get; private set; }

    public Guid BillerServiceId { get; private set; }

    public decimal Amount { get; private set; }

    public decimal Fee { get; private set; }

    public decimal Total => Amount + Fee;

    public PaymentLifecycleStatus Status { get; private set; } =
        PaymentLifecycleStatus.Initiated;

    private Payment()
    {
        // Used by Entity Framework Core.
    }

    public Payment(
        Guid id,
        string reference,
        string idempotencyKey,
        Guid walletId,
        Guid billerServiceId,
        decimal amount,
        decimal fee)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Payment ID is required.", nameof(id));

        if (string.IsNullOrWhiteSpace(reference))
            throw new ArgumentException("Payment reference is required.", nameof(reference));

        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new ArgumentException("Idempotency key is required.", nameof(idempotencyKey));

        if (walletId == Guid.Empty)
            throw new ArgumentException("Wallet ID is required.", nameof(walletId));

        if (billerServiceId == Guid.Empty)
            throw new ArgumentException("Biller service ID is required.", nameof(billerServiceId));

        if (amount < MinimumAmount || amount > MaximumAmount)
            throw new ArgumentOutOfRangeException(
                nameof(amount),
                $"Amount must be between {MinimumAmount} and {MaximumAmount} EGP.");

        if (fee < 0)
            throw new ArgumentOutOfRangeException(
                nameof(fee),
                "Fee cannot be negative.");

        if (fee > decimal.MaxValue - amount)
            throw new ArgumentOutOfRangeException(
                nameof(fee),
                "Payment total is too large.");

        Id = id;
        Reference = reference.Trim();
        IdempotencyKey = idempotencyKey.Trim();
        WalletId = walletId;
        BillerServiceId = billerServiceId;
        Amount = amount;
        Fee = fee;
    }

    public void TransitionTo(PaymentLifecycleStatus newStatus)
    {
        if (Status == newStatus)
            return;

        if (!CanTransitionTo(newStatus))
        {
            throw new InvalidOperationException(
                $"Cannot change payment status from {Status} to {newStatus}.");
        }

        Status = newStatus;
    }

    private bool CanTransitionTo(PaymentLifecycleStatus newStatus)
    {
        return Status switch
        {
            PaymentLifecycleStatus.Initiated =>
                newStatus == PaymentLifecycleStatus.FundsHeld ||
                newStatus == PaymentLifecycleStatus.Rejected,

            PaymentLifecycleStatus.FundsHeld =>
                newStatus == PaymentLifecycleStatus.SentToBiller,

            PaymentLifecycleStatus.SentToBiller =>
                newStatus == PaymentLifecycleStatus.Completed ||
                newStatus == PaymentLifecycleStatus.Failed ||
                newStatus == PaymentLifecycleStatus.Unknown,

            PaymentLifecycleStatus.Unknown =>
                newStatus == PaymentLifecycleStatus.Completed ||
                newStatus == PaymentLifecycleStatus.Failed,

            PaymentLifecycleStatus.Failed =>
                newStatus == PaymentLifecycleStatus.Refunded,

            _ => false
        };
    }
}
