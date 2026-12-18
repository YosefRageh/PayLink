# Phase 2 hard-case test map

The following map points to the automated test evidence in `PayLink/tests/PayLink.Tests`. It distinguishes isolated application/domain tests from end-to-end SQL Server checks; those are not interchangeable.

| # | Required hard case | Current automated evidence | Boundary / note |
|---|---|---|---|
| 1 | Duplicate payment with the same idempotency key | `PaymentProcessingTests.ProcessAsync_WithSameIdempotencyKey_ShouldReturnExistingPayment`; `TopUpNetCallbackTests.HandleAsync_WhenSameCallbackIsRepeated_ShouldNotDuplicateLedgerEntries` | Application-level idempotency and callback idempotency are covered. A SQL Server race test for two simultaneous requests with the same key should still be run. |
| 2 | Biller timeout leaves payment Unknown and funds held | `PaymentProcessingTests.ProcessAsync_WhenBillerTimesOut_ShouldKeepFundsHeldAndMarkUnknown`; retry tests cover later status polling | Uses a short injected timeout in the unit test rather than waiting 12 seconds. Unknown is deliberately not auto-refunded. |
| 3 | AquaCo rejects a payment above the outstanding bill | `InfrastructureCoverageTests.AquaCoSoapGateway_ShouldRejectAmountAboveOutstandingBill`; `PaymentProcessingTests.ProcessAsync_WhenBillerFails_ShouldReleaseHeldFunds` | Adapter rejection and failed-payment hold release are tested separately. |
| 4 | Two concurrent payments must not overspend one wallet | `InfrastructureCoverageTests.Wallet_ConcurrentLedgerUpdates_ShouldRejectTheStaleWriter`; model test asserts `BalanceVersion` is a concurrency token | Test uses EF Core InMemory to verify stale-writer detection. Run the isolated SQL Server Compose integration workflow before claiming relational concurrency verified. |
| 5 | Notification outage retries and eventually dead-letters | `OutboxDispatcherTests.Dispatcher_WhenNotificationFails_ShouldScheduleRetry`; `OutboxDispatcherTests.OutboxMessage_AfterMaximumFailures_ShouldMoveToDeadLetter` | Uses the logging notification abstraction and a failing test double; no real SMS/push provider is connected. |
| 6 | Duplicate TopUpNet success callback | `TopUpNetCallbackTests.HandleAsync_WhenSameCallbackIsRepeated_ShouldNotDuplicateLedgerEntries` | Tests repeated callback handling and ledger idempotency. |
| 7 | Settlement file says completed while PayLink says Failed | `NetCoSettlementReconciliationTests.ReconcileAsync_WhenPaymentIsFailedButSettlementIsCompleted_ShouldFlagStatusMismatch` | Flags the discrepancy for review; reconciliation does not silently change payment state. |
| 8 | Add another service without changing payment processing | `InfrastructureCoverageTests.BillerGatewayResolver_ShouldReuseExistingAdapterForNewCatalogService` | Additional catalog services under an already-integrated provider reuse that provider adapter. A brand-new provider needs a new adapter and a provider mapping. |

## Execution

Run the full suite with:

```powershell
dotnet test PayLink/PayLink.slnx -c Release
```

The repository root `docker-compose.yml` provides the reproducible SQL Server + API + frontend stack. Use `start-paylink.ps1` and `docs/deployment.md`. Hard case #4 is currently proven with an EF InMemory stale-writer test; the release checklist calls out that a separate SQL Server concurrent-request integration test remains before claiming full relational race coverage.
