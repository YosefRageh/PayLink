# PayLink design pattern mapping

The mapping below names patterns that are visible in the current source. Where
the implementation is a lightweight variant rather than a textbook GoF class
hierarchy, that distinction is stated explicitly.

| Pattern | Problem | Before / alternative | Final implementation | Source mapping |
|---|---|---|---|---|
| Adapter | Each biller uses a different protocol and response contract. | Put REST, SOAP, and callback branches inside the payment use case. | Translate provider-specific requests and results to `IBillerGateway` / `BillerResult`. | `IBillerGateway`, `ElectroCoRestGateway`, `AquaCoSoapGateway`, `TopUpNetAsyncGateway`, `NetCoGateway` |
| Resolver / Simple Factory | The payment workflow needs the correct adapter from a service ID. | Construct provider adapters inside `PaymentProcessingService`. | Resolve an already-registered adapter through a single registry. | `IBillerGatewayResolver`, `BillerGatewayResolver` |
| Repository | Application workflows should not depend directly on EF Core queries. | Let application services query database tables directly. | Expose payment, wallet, retry-schedule, and outbox operations behind interfaces. | `IPaymentRepository`, `IWalletRepository`, `IPaymentRetryScheduleRepository`, `IOutboxMessageRepository` |
| State machine (State-pattern-inspired) | Payment transitions must reject invalid lifecycle changes. | Assign enum values freely in controllers and services. | `Payment.TransitionTo` enforces an explicit transition table for Initiated, FundsHeld, SentToBiller, Unknown, Completed, Failed, Rejected, and Refunded. | `Payment`, `PaymentStatus` |
| Transactional Outbox | Notification provider outages must not lose events or reverse payment state. | Call notification provider inline or fire-and-forget. | Save a notification event with payment/ledger state; a worker retries and dead-letters failures. | `PaymentNotificationOutbox`, `OutboxMessage`, `OutboxDispatcher`, `OutboxBackgroundService` |
| Retry Policy object | Timeout and retry delays should be consistent and testable. | Hard-code delays at individual call sites. | Encapsulate 10-second request timeout and 1/5/15-minute retry schedule in one policy object. | `BillerRetryPolicy`, `PaymentRetryProcessor` |

## Review of AI-assisted suggestions

- **Adapter boundary:** accepted because provider formats should not leak into
  payment processing. The team retained the existing `IBillerGateway` contract.
- **Persisted wallet balance:** rejected because the brief makes ledger entries
  the source of truth. The final implementation derives balances and adds a
  concurrency token instead of storing a duplicate balance.
- **Placeholder endpoints to satisfy the 20-route count:** rejected. Routes were
  added only for account, wallet, biller, payment query, refund, agent, admin
  settings, and reporting use cases that have request/response behavior.
- **Direct refund balance update:** rejected. Refund approval appends a `Refund`
  ledger entry and transitions the payment to Refunded.
- **Testing against the existing running SQL volume:** rejected to protect the
  existing database. A dedicated Compose profile is provided for isolated
  validation.
