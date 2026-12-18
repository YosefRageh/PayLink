namespace PayLink.Domain;

/// <summary>One line of the ledger. Written once, never changed or deleted.</summary>
public sealed record LedgerEntry(
    long Id,
    long WalletId,
    Bucket Bucket,
    Money Amount,                // signed: + adds money, - removes money
    EntryType Type,
    string PaymentRef,           // empty for top-ups
    string IdempotencyKey,       // UNIQUE across the whole ledger
    DateTimeOffset CreatedAt,
    DateOnly Date);

public sealed record Balance(Money Available, Money Held);

public sealed record WalletInfo(
    long Id,
    string Name,
    OwnerType Owner,
    VerificationLevel Level,
    bool BlockedManually,
    DateTimeOffset BlockedUntil);

public sealed record PaymentRecord(
    string Ref,
    long WalletId,
    long AgentId,                // 0 = paid by the customer, not at an agent terminal
    Money Amount,                // the bill amount
    Money Fee,                   // PayLink service fee
    Money Commission,            // agent commission, set when the payment is charged
    PaymentStatus Status,
    DateOnly Date);

public sealed record HoldResult(bool Held, RejectReason Reason, string PaymentRef);

public sealed record RefundResult(bool Refunded, string Reason);

/// <summary>Who did what, when and why (FR-25).</summary>
public sealed record AuditEntry(
    long Id,
    DateTimeOffset At,
    string Actor,
    string Action,
    string Reason,
    long WalletId,
    string PaymentRef,
    Money Amount);
