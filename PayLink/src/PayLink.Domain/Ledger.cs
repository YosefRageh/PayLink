namespace PayLink.Domain;

public sealed class DuplicateIdempotencyKeyException : InvalidOperationException
{
    public DuplicateIdempotencyKeyException(string key) : base($"Duplicate idempotency key: {key}") { }
}

/// <summary>
/// Append-only list of money movements. There is NO update and NO delete.
/// A balance is never stored: it is always the sum of entries (FR-5).
/// Not thread-safe on its own: WalletService locks around it.
/// </summary>
public sealed class Ledger
{
    private readonly List<LedgerEntry> _entries = new();
    private readonly HashSet<string> _keys = new();

    /// <summary>Adds an entry and gives it an id. Throws <see cref="DuplicateIdempotencyKeyException"/> if the key was used.</summary>
    public LedgerEntry Append(LedgerEntry entry)
    {
        if (!_keys.Add(entry.IdempotencyKey)) throw new DuplicateIdempotencyKeyException(entry.IdempotencyKey);
        var stored = entry with { Id = _entries.Count + 1 };
        _entries.Add(stored);
        return stored;
    }

    public Money Balance(long walletId, Bucket bucket)
    {
        var total = Money.Zero;
        foreach (var entry in _entries)
            if (entry.WalletId == walletId && entry.Bucket == bucket)
                total += entry.Amount;
        return total;
    }

    /// <summary>Entries of one wallet, oldest first.</summary>
    public IReadOnlyList<LedgerEntry> EntriesFor(long walletId) =>
        _entries.Where(e => e.WalletId == walletId).ToList();

    public IReadOnlyList<LedgerEntry> All => _entries.AsReadOnly();

    public bool HasKey(string key) => _keys.Contains(key);
}
