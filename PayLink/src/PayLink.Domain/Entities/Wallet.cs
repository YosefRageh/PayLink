
using PayLink.Domain.Enums;

namespace PayLink.Domain.Entities;

public sealed class Wallet
{
    private readonly List<LedgerEntry> _entries = new();

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    // Incremented whenever the ledger changes; EF uses it for optimistic concurrency.
    public long BalanceVersion { get; private set; }

    public IReadOnlyCollection<LedgerEntry> Entries => _entries.AsReadOnly();

    public decimal AvailableBalance =>
        _entries.Sum(entry => entry.Type switch
        {
            LedgerEntryType.Credit => entry.Amount,
            LedgerEntryType.Hold => -entry.Amount,
            LedgerEntryType.Release => entry.Amount,
            LedgerEntryType.Refund => entry.Amount,
            _ => 0m
        });

    public decimal HeldBalance =>
        _entries.Sum(entry => entry.Type switch
        {
            LedgerEntryType.Hold => entry.Amount,
            LedgerEntryType.Capture => -entry.Amount,
            LedgerEntryType.Release => -entry.Amount,
            _ => 0m
        });

    private Wallet()
    {
        // Used by Entity Framework Core.
    }

    public Wallet(Guid id, Guid userId)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Wallet ID is required.", nameof(id));

        if (userId == Guid.Empty)
            throw new ArgumentException("User ID is required.", nameof(userId));

        Id = id;
        UserId = userId;
    }

    public void Deposit(decimal amount, Guid paymentId)
    {
        ValidateAmount(amount);
        ValidatePaymentId(paymentId);

        if (HasEntry(paymentId, LedgerEntryType.Credit))
            throw new InvalidOperationException(
                "This payment has already been credited.");

        AddEntry(amount, paymentId, LedgerEntryType.Credit);
    }

    public void HoldFunds(decimal amount, Guid paymentId)
    {
        ValidateAmount(amount);
        ValidatePaymentId(paymentId);

        if (HasEntry(paymentId, LedgerEntryType.Hold))
            throw new InvalidOperationException(
                "Funds have already been held for this payment.");

        if (AvailableBalance < amount)
            throw new InvalidOperationException(
                "Insufficient available balance.");

        AddEntry(amount, paymentId, LedgerEntryType.Hold);
    }

    public void CaptureFunds(decimal amount, Guid paymentId)
    {
        ValidateAmount(amount);
        ValidatePaymentId(paymentId);
        ValidatePendingHold(amount, paymentId);

        AddEntry(amount, paymentId, LedgerEntryType.Capture);
    }

    public void ReleaseFunds(decimal amount, Guid paymentId)
    {
        ValidateAmount(amount);
        ValidatePaymentId(paymentId);
        ValidatePendingHold(amount, paymentId);

        AddEntry(amount, paymentId, LedgerEntryType.Release);
    }

    public void RefundFunds(decimal amount, Guid paymentId)
    {
        ValidateAmount(amount);
        ValidatePaymentId(paymentId);

        if (HasEntry(paymentId, LedgerEntryType.Refund))
            throw new InvalidOperationException("This payment has already been refunded.");

        var capturedAmount = _entries
            .Where(entry => entry.PaymentId == paymentId)
            .Sum(entry => entry.Type switch
            {
                LedgerEntryType.Capture => entry.Amount,
                LedgerEntryType.Refund => -entry.Amount,
                _ => 0m
            });

        if (capturedAmount != amount)
            throw new InvalidOperationException("The payment does not have a matching captured amount to refund.");

        AddEntry(amount, paymentId, LedgerEntryType.Refund);
    }

    private void ValidatePendingHold(decimal amount, Guid paymentId)
    {
        var heldAmount = _entries
            .Where(entry => entry.PaymentId == paymentId)
            .Sum(entry => entry.Type switch
            {
                LedgerEntryType.Hold => entry.Amount,
                LedgerEntryType.Capture => -entry.Amount,
                LedgerEntryType.Release => -entry.Amount,
                _ => 0m
            });

        if (heldAmount != amount)
            throw new InvalidOperationException(
                "The payment does not have a matching pending hold.");
    }

    private bool HasEntry(Guid paymentId, LedgerEntryType type)
    {
        return _entries.Any(entry =>
            entry.PaymentId == paymentId && entry.Type == type);
    }

    private void AddEntry(
        decimal amount,
        Guid paymentId,
        LedgerEntryType type)
    {
        var entry = new LedgerEntry(
            Guid.NewGuid(),
            Id,
            paymentId,
            amount,
            type);

        _entries.Add(entry);
        BalanceVersion++;
    }

    private static void ValidateAmount(decimal amount)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(amount), "Amount must be greater than zero.");
    }

    private static void ValidatePaymentId(Guid paymentId)
    {
        if (paymentId == Guid.Empty)
            throw new ArgumentException(
                "Payment ID is required.", nameof(paymentId));
    }
}
