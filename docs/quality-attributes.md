# Quality Attributes Analysis — PayLink Phase 2

- Performance: Keeps payment endpoints responsive by offloading notifications and reconciliation via the SQL outbox and enforcing timeouts on external biller calls. Trade-off: minor delay before notifications and reconciliation reflect new payments.
- Availability: Protects against lost events and duplicate charges using idempotency keys, append-only ledger records, AddOutboxMessages.sql, AddPaymentRetrySchedules.sql, and /health checks. Trade-off: retries must be bounded to avoid overloading degraded billers.
- Modifiability: Separates responsibilities across PayLink.API, PayLink.Application, PayLink.Domain, and PayLink.Infrastructure with per-provider adapters for ElectroCo, NetCo, and AquaCo. Trade-off: more files and indirection than a single service.
