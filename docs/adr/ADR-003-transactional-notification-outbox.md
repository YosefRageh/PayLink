# ADR-003: Persist notification events through an outbox

- **Status:** Accepted
- **Date:** 2026-12-18
- **Decision owners:** PayLink team

## Context

A payment may be committed even when an SMS or push provider is unavailable.
Calling a notification provider inline and treating its failure as a payment
failure would be financially incorrect. Persisting a payment without persisting
its notification intent can also lose a notification after a process crash.

## Options considered

1. **Synchronous notification call before payment commit:** couples payment
   availability to the provider and risks delaying or reversing financial work.
2. **Fire-and-forget background task:** avoids blocking the request but can lose
   the task if the process stops before it is executed.
3. **Transactional outbox:** persist the payment/ledger change and an outbox event
   in the same database save, then dispatch and retry independently.

## Decision

Use the transactional outbox for payment-completed, payment-failed, and
payment-pending notifications. `PaymentNotificationOutbox` records events;
`OutboxDispatcher` retries delivery and moves repeatedly failing messages to a
dead-letter state. The current notification implementation is a local logging
mock, not a real SMS or push provider.

## Consequences

- Notification failure does not undo a completed payment or wallet capture.
- Retry state is persisted and observable.
- A provider adapter can replace the logging mock without changing payment
  processing.
- NetCo reconciliation is currently synchronous request/response; it has not
  yet been split into an independent event-driven worker or service.
