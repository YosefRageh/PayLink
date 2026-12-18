# PayLink demo smoke test

Use this checklist before recording the demonstration.

## 1. Start the stack

From the repository root, start Docker Desktop and run:

```powershell
.\start-paylink.ps1
```

Use the URL printed by the script. The usual URL is `http://localhost:18080`.

## 2. Create a customer and wallet

1. Open **My wallet**.
2. Register a new demo customer with a phone number not already used in this local database.
3. Confirm the generated Wallet ID is displayed and available to the payment form.
4. Select **Simulate verification** and confirm the account shows Verified.

## 3. Simulated top-up

1. Enter `500` for the top-up amount.
2. Select `Simulated card`.
3. Submit once.
4. Confirm Available Balance is EGP 500.00 and Held Balance is EGP 0.00.
5. Confirm one Credit ledger entry is present in wallet transactions.

Top-up is simulated; no real card is charged and no agent receives real cash.

## 4. ElectroCo payment

1. Open **New payment**.
2. Select **ElectroCo / Electricity**.
3. Enter EGP 100.00 and request a quote.
4. Confirm EGP 2.50 fee and EGP 102.50 total.
5. Submit once.
6. Confirm `Completed`, a payment reference/ID, and Available Balance EGP 397.50 with no held balance.

## 5. NetCo payment

1. Select **NetCo / Internet**.
2. Enter EGP 50.00 and request a quote.
3. Confirm EGP 2.00 fee and EGP 52.00 total.
4. Submit once.
5. Confirm `Completed`.

## 6. NetCo reconciliation

1. Copy the Payment ID and Reference from the newly completed NetCo payment.
2. Prepare a CSV with this exact header and one row populated with the values from that payment:

```csv
PaymentId,Reference,Amount,Fee,Total,Status
<Payment-ID>,<Reference>,50.00,2.00,52.00,Completed
```

3. Open **NetCo Reconciliation**, select the CSV, and run reconciliation.
4. For the matching record, expect `totalRecords = 1`, `matchedRecords = 1`, and an empty `discrepancies` array.
5. Optionally make a second CSV with a deliberately wrong amount or status to demonstrate a discrepancy. Do not alter the original completed payment; reconciliation reports differences and does not automatically change wallet balances or payment state.

## 7. Failure and refund demonstration

The AquaCo mock's default outstanding bill amount is EGP 1,000.

1. Create a test payment that exceeds that amount (for example EGP 1,200) only if the wallet has sufficient funds for the amount and fee.
2. Confirm the biller rejects the payment and the wallet hold is released.
3. For a refund demonstration, submit a refund request for a completed payment and approve/reject it through the support API using the local `X-Admin-Key`.
4. Confirm the refund is represented by a separate ledger entry and the wallet balance changes only after approval.

Refund/support operations are API-driven in this build; the current frontend does not provide a complete dedicated refund approval screen. Do not describe a UI screen that is not present.

## 8. Admin/support API key

The local admin key is generated in `.env`. It is not printed by the startup script. For local API calls, read `PAYLINK_ADMIN_API_KEY` from `.env` and send it in the `X-Admin-Key` header. Never commit or share `.env`.

## 9. Tests and CI

With the .NET 10 SDK:

```powershell
.\scripts\test-paylink.ps1
```

GitHub Actions runs the automated checks on pushes and pull requests targeting `main`. Capture the actual successful workflow run for the demo; a local green test result does not by itself prove that GitHub CI has passed.
