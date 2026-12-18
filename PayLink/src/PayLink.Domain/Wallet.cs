namespace PayLink.Domain;

/// <summary>
/// A customer, agent or system wallet. Note: it holds NO balance: balances are computed from the ledger.
/// </summary>
public sealed class Wallet
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    public OwnerType Owner { get; init; }
    public VerificationLevel Level { get; set; } = VerificationLevel.Basic;

    /// <summary>Support can block and unblock an account (FR-21).</summary>
    public bool BlockedManually { get; set; }

    /// <summary>Set by the velocity rule: the account cannot pay before this time.</summary>
    public DateTimeOffset BlockedUntil { get; set; } = DateTimeOffset.MinValue;

    /// <summary>Times of recent payment attempts (used by the velocity rule).</summary>
    public Queue<DateTimeOffset> RecentAttempts { get; } = new();

    public WalletInfo ToInfo() => new(Id, Name, Owner, Level, BlockedManually, BlockedUntil);
}
