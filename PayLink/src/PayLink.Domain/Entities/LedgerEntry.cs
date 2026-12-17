
using PayLink.Domain.Enums;

namespace PayLink.Domain.Entities;

public sealed class LedgerEntry
{
    public Guid Id { get; private set; }

    public Guid WalletId { get; private set; }

    public Guid PaymentId { get; private set; }

    public decimal Amount { get; private set; }

    public LedgerEntryType Type { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    private LedgerEntry()
    {
        // Used by Entity Framework Core.
    }

    public LedgerEntry(
        Guid id,
        Guid walletId,
        Guid paymentId,
        decimal amount,
        LedgerEntryType type)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Ledger entry ID is required.", nameof(id));

        if (walletId == Guid.Empty)
            throw new ArgumentException("Wallet ID is required.", nameof(walletId));

        if (paymentId == Guid.Empty)
            throw new ArgumentException("Payment ID is required.", nameof(paymentId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(amount), "Amount must be greater than zero.");

        if (!Enum.IsDefined(type))
            throw new ArgumentOutOfRangeException(nameof(type));

        Id = id;
        WalletId = walletId;
        PaymentId = paymentId;
        Amount = amount;
        Type = type;
        CreatedAtUtc = DateTime.UtcNow;
    }
}
