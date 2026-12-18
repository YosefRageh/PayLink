# Member 2 – Technical summary (Accounts & Wallet, Fees & Commissions)

Stack: C# / .NET 10, layered (`PayLink.Domain`, `PayLink.Application`), xUnit tests in `PayLink.Tests`.

## What was implemented
| Area | Files | What it does |
|---|---|---|
| Money | `Domain/Money.cs` | Exact amount on `decimal`, max 2 decimals (3+ decimals is an error, never silently rounded). `Money.Round` rounds half up. No `float`/`double` anywhere. |
| Business rules | `Application/Configuration/BusinessRules.cs` | All numbers of brief section 2.6 (fees, limits, velocity, commission, promotion) as configuration. Bind from `appsettings.json` or `BusinessRulesLoader.FromJson`. Sample: `docs/member2/business-rules.sample.json` (FR-24). |
| Fees & Commissions | `Application/Fees/` | `FeeCalculator` -> `FeeStrategyFactory` -> `FixedFee` / `PercentageFee` / `TieredFee`, wrapped by `PromotionFee`. Agent commission = 40% of the fee, half up. `Reload()` swaps values without restart. |
| Ledger | `Domain/Ledger.cs` | Append-only; unique idempotency key per entry; balances are always the sum of entries (FR-5). No update, no delete. |
| Accounts & Wallet | `Application/Wallets/WalletService.cs` | Register customer/agent, upgrade, top-up, balance (available + held), history, `Hold`, `Release`, `Charge`, `Refund`, block/unblock, update limits. |
| Payment checks | `Application/Wallets/PaymentChecks.cs` | Chain: blocked account -> min -> max -> daily limit (5,000 / 30,000) -> velocity (>5 in 60 s blocks 10 min). |
| Audit log | `Application/Wallets/AuditLog.cs` | Who / when / why for every money movement and admin action (FR-25). |

Money flow of one payment (brief 2.2): `Hold` moves amount+fee AVAILABLE -> HELD. `Charge` spends the held money: amount to the "billers" wallet, fee to PayLink, 40% of the fee from PayLink to the agent (only with an agent and a fee). `Release` returns the held money after a failure.
Two system wallets keep the books balanced (PayLink income = id 1, money owed to billers = id 2). A test proves the sum of all ledger entries always equals the sum of top-ups.

## Requirements covered
FR-1, 2, 3, 4, 5, 10 (money side), 12, 16 (fee rules), 17, 18, 19, 21, 24, 25, 27.

## Hard cases (tests)
| # | Test |
|---|---|
| 1 | `PaymentTests.SameIdempotencyKeyReturnsTheFirstResultAndChargesOnce`, `ARejectedRequestRepeatedGivesTheSameRejection` |
| 2 | `PaymentTests.MoneyStaysHeldWhileTheBillerHasNotAnswered` |
| 3 | `PaymentTests.RefusedPaymentGivesTheMoneyBack` |
| 4 | `WalletConcurrencyTests.TwoSimultaneousPaymentsOnlyOneSucceeds` (2 tasks, 200 rounds) and `ManyThreadsNeverMakeTheBalanceNegative` (40 tasks) |

## TDD evidence (git history)
Four features, each with `test:` (red) -> `feat:` (green) -> `refactor:` commits:
1. Fee calculation -> Strategy + Decorator + Factory.
2. Ledger and wallet basics -> helper methods.
3. Hold / release / charge / limits / velocity -> Chain of Responsibility.
4. Admin actions, refund, audit, reload (red -> green).

## Tests
88 unit tests, all passing when the project was built. Coverage was NOT measured by the author of this summary: run it in CI (see integration.md) and write the real number here.

## Assumptions and limits 
- Storage is in memory inside `WalletService` (the module's public interface). The team's Infrastructure layer maps it to tables `wallets`, `ledger_entries` (unique `idempotency_key`), `payments`, `audit_log`. With a database the `lock` becomes a row lock on the wallet row (`SELECT ... FOR UPDATE` / a serializable transaction).
- No REST controllers are included: the API layer calls `WalletService` and `FeeCalculator`.
- The daily limit counts the bill amount of held or completed payments (not the fee). Failed payments do not count.
- Velocity counts payment attempts that passed the earlier checks.
- Refund of a completed payment returns amount + fee and reverses PayLink's fee and the agent's commission. It is refused if the agent already spent the commission, so no balance becomes negative.
- The payment state machine (Initiated, SentToBiller, Unknown...) belongs to Payment Processing. This module only tracks Held / Released / Charged / Refunded.
