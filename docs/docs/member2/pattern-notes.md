# Pattern notes (Member 2)

> The brief asks for each pattern: problem, code before, AI refactoring prompt and answer, YOUR critique, final code.
> "Code before" and "final code" are real commits. Paste YOUR real prompts and the AI answers where marked.

| Pattern | Folder | "Before" commit | "After" commit |
|---|---|---|---|
| Strategy | `PayLink/src/PayLink.Application/Fees/FeeStrategies.cs` | `feat: implement fee calculation and agent commission (green)` | `refactor: split fee logic into Strategy classes...` |
| Decorator (promotion) | `.../Fees/FeeStrategies.cs` (`PromotionFee`) | same | same |
| Factory | `.../Fees/FeeStrategyFactory.cs` | same | same |
| Chain of Responsibility | `.../Wallets/PaymentChecks.cs` | `feat: hold, release, charge, limits, velocity...` | `refactor: replace if/else rules in Hold with a Chain of Responsibility` |

## 1. Strategy + Decorator + Factory (fees)
**Problem.** Every fee type (fixed, percentage, tiered) was one `switch` in `FeeCalculator.Fee`. A new fee type or a promotion meant editing that method and risking the others.
**Before.** The `switch (rule.Type)` version (green commit).
**After.** One class per fee type. `PromotionFee` wraps any strategy and returns 0 inside the date window (Decorator). `FeeStrategyFactory` builds the right object from the configuration. `FeeCalculator` only validates the amount and delegates. The 17 fee tests did not change.
**AI prompt / answer:** *paste yours here*
**Critique (real points):**
- A generic "rule engine" was possible but is over-engineering for four billers.
- Dates are `DateOnly`, so the inclusive start/end comparison is exact (no time-of-day surprises).
- A new fee type needs a new class AND a new line in the factory's `switch`: the factory still has to be edited. Acceptable here; a registry would remove it but adds complexity.

## 2. Chain of Responsibility (payment checks)
**Problem.** `Hold` had about 40 lines of nested `if/else` for blocked account, min, max, daily limit and velocity. A new fraud rule meant editing the middle of that method.
**Before.** Green commit of feature 3.
**After.** Each rule is a class with `Test()`; `PaymentCheck.Check` runs it and passes on to the next. `PaymentChecks.BuildDefault()` defines the order. A new rule = one class + one line. The 31 payment tests did not change.
**AI prompt / answer:** *paste yours here*
**Critique:**
- Order matters: the velocity check records an attempt, so it must run after the cheap checks; otherwise rejected requests would count towards the limit.
- The velocity check changes the wallet (blocks it). A "check" with side effects is a design smell; kept because the rule needs state, and documented in the class comment.
- The chain is built once per `WalletService`; all checks are stateless apart from the wallet they receive, so sharing it between calls is safe (calls are serialized by the lock anyway).
