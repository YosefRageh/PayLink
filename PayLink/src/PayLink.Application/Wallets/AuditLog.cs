using PayLink.Domain;

namespace PayLink.Application.Wallets;

/// <summary>Append-only audit trail (FR-25). Not thread-safe on its own: WalletService locks around it.</summary>
public sealed class AuditLog
{
    private readonly List<AuditEntry> _entries = new();

    public void Record(AuditEntry entry) => _entries.Add(entry with { Id = _entries.Count + 1 });

    public IReadOnlyList<AuditEntry> Entries => _entries.AsReadOnly();
}
