# ADR-001: Append-only wallet ledger

- **Status:** Accepted
- **Date:** 2026-12-18
- **Decision owners:** PayLink team

## Context

Wallet balances are financial state. Updating a mutable `Balance` column makes it
harder to explain, replay, reconcile, and audit every movement. The brief also
requires all money movement to have a ledger entry.

## Options considered

1. **Mutable balance column:** simple reads, but every operation must update the
   balance and history consistently; a missed update can silently desynchronize
   the balance and transaction history.
2. **Append-only ledger with derived balances:** every credit, hold, capture,
   release, and refund appends a row; available and held balances are calculated
   from those rows. Reads require aggregation or a future projection/cache.
3. **Ledger plus cached balance:** faster reads, but introduces a second source
   of state and requires strict projection repair and reconciliation.

## Decision

Use the append-only ledger as the source of truth. `Wallet.AvailableBalance` and
`Wallet.HeldBalance` are domain calculations over `LedgerEntry` rows and are
ignored by EF Core as persisted columns. `BalanceVersion` is a concurrency token
incremented with each ledger mutation; unique `(WalletId, PaymentId, Type)` keys
prevent duplicate entry types for the same payment and wallet.

## Consequences

- Every financial change is explainable from ledger entries.
- Refunds append a `Refund` row rather than editing a previous `Capture`.
- Concurrent stale wallet updates are rejected by EF Core optimistic concurrency.
- Balance reads require loading or aggregating entries; a read projection can be
  introduced later without becoming the financial source of truth.
