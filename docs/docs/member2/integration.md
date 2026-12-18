# Integration notes (read before merging)

## 1. Merge
The commits are patches built on a skeleton, so they only add `.cs` files, docs and no `.csproj`.
    git checkout -b member2-wallet-fees
    git am patches/*.patch              # if your folders differ: git am --directory=<prefix> patches/*.patch
If a name already exists in your Domain/Application (Money, Wallet, Ledger, ...), check the other branches first, and do NOT overwrite a teammate's file. Rename or merge by hand.

## 2. Project references (check your .csproj files)
- `PayLink.Application` references `PayLink.Domain`.
- `PayLink.Tests` references `PayLink.Domain` and `PayLink.Application` and uses xUnit (`xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`).
- `ImplicitUsings` and `Nullable` enabled; target `net10.0`.

## 3. Register in the API (Program.cs)
    var rules = builder.Configuration.GetSection("BusinessRules").Get<BusinessRules>() ?? BusinessRules.Default();
    builder.Services.AddSingleton(rules);
    builder.Services.AddSingleton<IClock, SystemClock>();
    builder.Services.AddSingleton<FeeCalculator>();
    builder.Services.AddSingleton<WalletService>();
Put the `BusinessRules` section of `business-rules.sample.json` into `appsettings.json`.

## 4. How Payment Processing uses it
    var fee = fees.Fee(billerId, amount, clock.Today);                         // step 3
    var hold = wallets.Hold(walletId, paymentRef, amount, fee, idempotencyKey, agentId);   // step 5
    if (!hold.Held) -> Rejected, show hold.Reason.Describe()
    ... call the biller ...
    completed -> wallets.Charge(paymentRef)      failed -> wallets.Release(paymentRef)

## 5. Run
    dotnet test
    dotnet test --collect:"XPlat Code Coverage"      # coverage (coverlet); add a threshold of 70% in CI
