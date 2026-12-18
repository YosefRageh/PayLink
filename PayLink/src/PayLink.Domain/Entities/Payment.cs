
using System;
using PayLink.Domain.Enums;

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

    public Guid? AgentUserId { get; private set; }

    public decimal Amount { get; private set; }

    public decimal Fee { get; private set; }

    public decimal Total => Amount + Fee;

    public PaymentStatus Status { get; private set; } =
        PaymentStatus.Initiated;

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

    public void AssignAgent(Guid agentUserId)
    {
        if (agentUserId == Guid.Empty)
            throw new ArgumentException("Agent user ID is required.", nameof(agentUserId));

        if (AgentUserId.HasValue && AgentUserId.Value != agentUserId)
            throw new InvalidOperationException("A payment cannot be reassigned to a different agent.");

        AgentUserId = agentUserId;
    }

    public void CompleteWalletFunding()
    {
        if (BillerServiceId != PayLink.Domain.Constants.BillerServiceIds.WalletFunding)
            throw new InvalidOperationException("Only wallet funding transactions can be completed directly.");

        if (Status != PaymentStatus.Initiated)
            throw new InvalidOperationException("Wallet funding transaction is already finalized.");

        Status = PaymentStatus.Completed;
    }

    public void TransitionTo(PaymentStatus newStatus)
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

    private bool CanTransitionTo(PaymentStatus newStatus)
    {
        return Status switch
        {
            PaymentStatus.Initiated =>
                newStatus == PaymentStatus.FundsHeld ||
                newStatus == PaymentStatus.Rejected,

            PaymentStatus.FundsHeld =>
                newStatus == PaymentStatus.SentToBiller,

            PaymentStatus.SentToBiller =>
                newStatus == PaymentStatus.Completed ||
                newStatus == PaymentStatus.Failed ||
                newStatus == PaymentStatus.Unknown,

            PaymentStatus.Completed =>
                newStatus == PaymentStatus.Refunded,

            PaymentStatus.Unknown =>
                newStatus == PaymentStatus.Completed ||
                newStatus == PaymentStatus.Failed,

            PaymentStatus.Failed =>
                newStatus == PaymentStatus.Refunded,

            _ => false
        };
    }
}
