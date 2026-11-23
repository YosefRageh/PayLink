# 📋 PayLink - Requirements
## 1. Problem Summary
PayLink is a digital wallet and bill-payment platform in Egypt (similar to Fawry or Vodafone Cash) used monthly by millions of customers to pay utility bills—such as electricity, water, mobile top-up, and internet—either directly through a mobile app or through agents operating PayLink terminals. Rather than waiting in queues at service offices, customers want fast and convenient bill payments, while billers rely on receiving accurate and timely settlements. 
PayLink generates revenue by charging a small service fee on payments and pays commissions to agents, while bearing significant financial and operational risk because it holds customer funds in wallets. Charging a customer twice, deducting money when a biller never received the payment, allowing negative balances, or losing financial traceability can damage customer trust, cause financial losses, and expose the company to regulatory consequences. 
#### To address this, our engineering team is building a reliable PayLink backend that enforces:
- **Financial correctness:** Using an append-only ledger where balances are derived from ledger entries rather than overwritten directly, placing holds on funds before confirmation, supporting idempotency keys for duplicate requests, handling concurrency safely, managing Unknown payment states and refunds, and supporting nightly reconciliation against biller settlement files. 
- **Clear business and fraud rules:** Enforcing verification-based daily limits, minimum and maximum transaction limits, configured fee rules (fixed, percentage, tiered, and promotional windows), agent commissions, velocity checks, and account blocks. 
- **Multi-biller integration and adaptability:** Integrating with diverse mock billers with distinct protocols and behaviors (such as ElectroCo, AquaCo, TopUpNet, and NetCo), isolating biller-specific logic so adding a new biller or absorbing the change request does not require altering unrelated modules. 
- **Operational visibility and resilience:** Delivering notifications with retries, recording every money movement and administrative action in an audit log, and sustaining peak monthly traffic.


| Stakeholder | Role in PayLink | Primary Needs & Concerns |
| :--- | :--- | :--- |
| **Customer** | End user who holds a wallet, tops up funds, inquires about bills, and pays bills via the app. | Clear bill details, fees, and totals before paying; accurate available and held balances; protection against double charges or unexplained failures; timely notifications and refunds when applicable. |
| **Agent** | Terminal operator/shop merchant who processes bill payments or top-ups on behalf of customers. | Reliable payment execution for walk-in customers and accurate commission payouts when payments complete. |
| **Support Staff** | Operational support team handling payment investigations, account blocks, reconciliation differences, and refund approvals. | Looking up any payment by reference with its full state/event history, blocking or unblocking accounts, reviewing reconciliation discrepancies, and approving refund requests. |
| **Admin** | System administrator managing billers/services, configurable rules/limits, and daily operational summaries. | Adding, editing, and disabling billers and services; updating fees and limits without redeployment; viewing daily totals for payments, fees earned, commissions paid, and biller failures. |
| **Billers** | Utility and service providers (such as electricity, water, mobile, and internet billers) that receive payments and provide settlement data. | Accurate payment requests/confirmations according to each biller's protocol and reliable settlement/reconciliation alignment. |
| **Management** | Leadership responsible for business growth, profitability, trust, and peak-load readiness. | Sustainable revenue from service fees, protection of customer funds and brand reputation, extensibility for new billers, and high throughput during busy periods. |
| **Regulators** | Oversight authorities monitoring financial integrity, consumer protection, and compliance. | Safe custody of customer funds, accurate ledger accounting, prevention of unauthorized or erroneous charges, and complete audit trails showing who did what, when, and why. |


## 3. User Stories & Acceptance Criteria
### US-01: Customer Registration with Basic Verification (FR-1) — Priority: Must
- **User Story:** As a Customer, I want to register an account and start with a basic verification level, so that I can access PayLink wallet and bill-payment services subject to basic limits. 
-	Given a prospective customer provides valid registration details, when they submit the registration request, then a customer account and wallet are created with a Basic verification level (5,000 EGP daily payment limit). 
### US-02: Upgrade Customer to Verified Level (FR-2) — Priority: Should
- **User Story:** As an Admin or Support Staff, I want to upgrade a customer's verification level to verified, so that their daily payment limit increases to support higher transaction volumes. 
-	Given an existing customer with a Basic verification level, when the account is upgraded to Verified, then the customer's daily payment limit becomes 30,000 EGP. 
### US-03: View Wallet Balances and Transaction History (FR-3) — Priority: Must
- **User Story:** As a Customer, I want to view my wallet's available balance, held balance, and transaction history, so that I know how much money I can spend and track my past activity. 
-	Given a registered customer with ledger entries in their wallet, when they request their wallet details and transaction history, then the system returns the available balance, held balance, and recorded transactions computed accurately from the ledger. 
### US-04: Top Up Wallet (FR-4) — Priority: Must
- **User Story:** As a Customer, I want to top up my wallet via a simulated card or agent cash, so that I have sufficient funds to pay bills. 
-	Given a valid wallet and an approved top-up request (simulated card or agent cash), when the top-up is processed, then a credit ledger entry is recorded, the customer's available balance increases by the exact decimal amount, and an audit entry is written. 
### US-05: Ledger-Derived Balances (FR-5) — Priority: Must
- **User Story:** As a System, I want every balance change to create a ledger entry with balances derived from the ledger, so that no wallet balance is ever overwritten directly and all money movements remain traceable. 
-	Given any wallet balance change (top-up, hold, capture/charge, release/refund, or commission), when the operation executes, then an immutable ledger entry is appended and available/held balances reflect the sum of relevant ledger entries. 
### US-06: Manage Billers and Services (FR-6) — Priority: Must
- **User Story:** As an Admin, I want to add, edit, and disable billers and services, so that the biller catalog stays accurate and active/inactive services are controlled safely. 
-	Given an authenticated admin, when they add a new biller/service, update its details, or disable an existing one, then the catalog reflects the change and disabled billers/services cannot accept new payment requests. 
### US-07: Browse Billers and Required Input Fields (FR-7) — Priority: Must
- **User Story:** As a Customer, I want to view active billers and the required input fields for each service, so that I provide the right identifier (such as meter number or phone number) within allowed limits. 
-	Given active billers exist in the catalog, when a customer requests the list of billers, then the system returns the active billers along with their required input fields and min/max amount rules. 
### US-08: Run Bill Inquiry Before Paying (FR-8) — Priority: Must
- **User Story:** As a Customer, I want to run a bill inquiry and see the bill amount, service fee, and total before paying, so that I know the exact cost before confirming payment. 
-	Given an active biller, valid required inputs (e.g., meter number), and configured fee rules, when the customer submits a bill inquiry, then the system queries the biller and returns the bill amount, calculated service fee, and total amount. 
### US-09: Pay a Bill from Wallet (FR-9) — Priority: Must
- **User Story:** As a Customer, I want to pay a bill from my wallet, so that my bill is settled without visiting a service office. 
-	Given an eligible customer, valid bill/amount, sufficient available wallet balance, and passing checks, when the customer submits a payment request, then the payment progresses through hold, biller call, and confirmation to Completed, and the customer receives completion notifications. 
### US-10: Idempotent Payment Requests (FR-10) — Priority: Must
- **User Story:** As a Customer (via the mobile app), I want a repeated payment request with the same idempotency key to return the original result, so that a slow network or retry never charges me twice. 
-	Given a payment request was already submitted with a specific idempotency key, when the same request is sent again with that same idempotency key, then no duplicate payment or duplicate charge occurs and the original payment result is returned. 
### US-11: Strict Payment Life Cycle Transitions (FR-11) — Priority: Must
- **User Story:** As a System Engineer, I want every payment to follow only the allowed state transitions in the payment life cycle, so that invalid states or premature refunds from Unknown never occur. 
-	Given a payment in a defined state (Initiated, FundsHeld, SentToBiller, Unknown, Failed, Completed, Rejected, or Refunded), when an event occurs, then the payment transitions strictly according to the allowed life cycle rules and rejects any disallowed transition. 
### US-12: Hold Funds Before Biller Call and Release on Failure (FR-12) — Priority: Must
- **User Story:** As a Customer, I want my payment amount held before calling the biller and released back to my available balance if the biller refuses, so that failed payments do not leave my money locked or lost. 
-	Given a payment passes checks and moves to FundsHeld, when the biller refuses the payment (Failed), then the held amount is released back to the wallet (Refunded), the customer is notified of failure, and an audit record is created. 
### US-13: Timeout Handling and Retry Schedule for Unknown Payments (FR-13) — Priority: Must
- **User Story:** As a Customer, I want a payment that times out to move to Unknown while keeping my funds held and retrying re-queries, so that slow or uncertain biller responses are resolved safely before any refund. 
-	Given a payment is sent to a live biller and no answer arrives within the 10-second timeout, when the timeout triggers, then the payment becomes Unknown, funds remain held (not auto-refunded), the customer is informed it is being processed, and re-queries are scheduled after 1, 5, and 15 minutes (up to 3 retries). 
### US-14: Asynchronous Callbacks with Duplicate Protection (FR-14) — Priority: Must
- **User Story:** As a System Engineer, I want the system to process asynchronous callbacks from TopUpNet and ignore duplicate callbacks, so that delayed top-up outcomes update the payment once accurately. 
-	Given a TopUpNet payment is awaiting an asynchronous callback, when TopUpNet sends a callback (success or failed) and later sends a duplicate callback with the same outcome, then the payment state updates once and the duplicate callback is ignored and logged. 
### US-15: Multi-Biller Support (FR-15) — Priority: Must
- **User Story:** As a Customer, I want to pay bills across multiple billers with different protocols (ElectroCo, AquaCo, TopUpNet), so that I can use one wallet for different utility types. 
-	Given configured integrations for ElectroCo (REST/JSON), AquaCo (SOAP-style XML over HTTP), and TopUpNet (asynchronous REST/JSON), when a payment is routed to any of those billers, then the corresponding adapter translates the request and handles its specific response behavior. 
### US-16: Fee Calculation Including Promotions (FR-16) — Priority: Must
- **User Story:** As a Customer, I want service fees calculated accurately according to biller rules and active promotion windows, so that I am charged the right fee at all times. 
-	Given configured fee rules (2.50 EGP fixed for electricity/water; 1.5% with 1 EGP minimum for mobile top-up; 2 EGP up to 200 EGP and 4 EGP above for internet) and optional promotion dates, when a bill fee is calculated, then a 0 fee is applied if the biller is within an active promotion window, otherwise the configured biller fee rule is applied using exact decimal arithmetic. 
### US-17: Agent Payment with Commission (FR-17) — Priority: Should
- **User Story:** As an Agent, I want to pay a bill on behalf of a customer and earn a commission when the payment completes, so that I am compensated for serving walk-in customers. 
-	Given an agent initiates a valid bill payment for a customer, when the payment reaches Completed, then a commission equal to 40% of the service fee is credited to the agent's wallet via ledger and audit entries. 
### US-18: Single-Payment and Daily Limit Enforcement (FR-18) — Priority: Must
- **User Story:** As a Customer, I want payments exceeding the single-payment limit or my daily limit to be rejected with a clear reason, so that spending stays within policy limits. 
-	Given a payment amount outside [5 EGP, 10,000 EGP] or exceeding the customer's remaining daily limit (5,000 EGP basic / 30,000 EGP verified), when the payment is evaluated, then the payment transitions to Rejected without holding funds and returns a clear rejection reason. 
### US-19: Velocity Rule Temporary Account Block (FR-19) — Priority: Should
- **User Story:** As a Risk / Fraud Control Mechanism, I want more than 5 payments within 60 seconds from one account to block the account for 10 minutes, so that rapid automated or abusive payment bursts are mitigated. 
-	Given an account has already made 5 payments within the last 60 seconds, when a 6th payment attempt occurs within that 60-second window, then the account is blocked for 10 minutes and the payment is rejected. 
### US-20: Search Payment by Reference with Full History (FR-20) — Priority: Must
- **User Story:** As Support Staff, I want to search for a payment by its reference and view its full history, so that I can investigate customer inquiries and disputes accurately. 
-	Given an existing payment with recorded state transitions and events, when a support employee searches by the payment reference, then the system returns the payment details along with its chronological history. 
### US-21: Block and Unblock Accounts (FR-21) — Priority: Should
- **User Story:** As Support Staff, I want to block and unblock accounts, so that compromised or suspicious accounts can be restricted and later restored when cleared. 
-	Given an active or blocked customer/agent account, when support blocks the account, then payments from that account are rejected while blocked, and when support unblocks it, normal operations can resume with an audit entry recorded. 
### US-22: Completion and Failure Notifications (FR-22) — Priority: Must
- **User Story:** As a Customer, I want to receive an SMS and a push notification when a payment completes or fails, so that I am promptly informed of my payment outcome. 
-	Given a payment reaches Completed or Failed, when the state outcome is finalized, then an SMS and a push notification are dispatched to the customer. 
### US-23: Notification Retry and Undelivered Marking (FR-23) — Priority: Should
- **User Story:** As a System Engineer, I want failed notifications to be retried up to 3 times and then marked undelivered, so that transient messaging outages do not block payments or loop infinitely. 
-	Given an SMS or email notification delivery attempt fails, when the notification retry policy runs, then the system retries up to 3 times and marks the notification undelivered if all attempts fail while keeping completed payments unaffected. 
### US-24: Dynamic Configuration of Fees and Limits (FR-24) — Priority: Should
- **User Story:** As an Admin, I want to edit fee and limit values without redeploying the system, so that business rules can be updated smoothly during operations. 
-	Given updated fee or limit configuration values, when an admin updates them through configuration, then subsequent inquiries and payments use the new values immediately without restarting or redeploying the application. 
### US-25: Audit Log for Money Movements and Admin Actions (FR-25) — Priority: Must
- **User Story:** As an Admin, I want every money movement and admin action written to an audit log, so that there is a complete record of who performed each action, when, and why. 
-	Given any money movement (top-up, hold, charge, refund, commission) or admin action (biller/service change, config update), when the action occurs, then an audit log entry is persisted containing the actor (who), timestamp (when), and reason/context (why). 
### US-26: Daily Reconciliation Report (FR-26) — Priority: Should
- **User Story:** As Support Staff or an Admin, I want the system to generate a daily reconciliation report from a biller settlement file, so that mismatches between PayLink records and biller settlements are flagged for review. 
-	Given PayLink payment records and a biller settlement file for a period, when reconciliation runs, then matching records are reconciled and any discrepancies (such as a payment marked Failed in PayLink but listed in the settlement file) are flagged in the reconciliation report. 
### US-27: Customer Refund Request with Support Approval (FR-27) — Priority: Could
- **User Story:** As a Customer, I want to request a refund for a completed payment, and as Support Staff, I want to review and approve valid refund requests, so that erroneous completed charges can be handled under controlled approval. 
-	Given a Completed payment, when a customer submits a refund request and support approves it, then the refund is recorded via ledger and audit entries according to approval rules. 
### US-28: Daily Operational Totals Dashboard Data (FR-28) — Priority: Could
- **User Story:** As an Admin, I want to view daily totals for payments, fees earned, commissions paid, and failures per biller, so that I can monitor daily platform performance at a glance. 
-	Given payments, fees, commissions, and biller failures recorded for a day, when the admin requests the daily totals, then the system returns aggregated daily figures for payments, fees earned, commissions paid, and failures broken down by biller. 



## 4. Non-Functional Requirements (NFRs)

| ID & Quality Attribute | Requirement Description | Measurable Target & Verification Method |
| :--- | :--- | :--- |
| **NFR-01: Correctness** | The system must prevent duplicate charges on retried requests/callbacks and ensure wallet balances never go negative under concurrent payments or derived ledger calculations. | 0 duplicate charges and 0 negative balances across concurrency and duplicate-request/callback automated test suites. |
| **NFR-02: Performance** | The backend must sustain high payment throughput against the mock billers without degrading correctness or stability. | Sustain ≥ 100 payments per second for 1 minute against mock billers, verified via load/performance testing. |
| **NFR-03: Resilience** | An outage or slow response in one biller must not block payments routed to other healthy billers or leave Unknown payments prematurely refunded. | 100% of payments to available billers continue succeeding when another biller is down or delayed (> 10s timeout), verified via fault-injection tests. |
| **NFR-04: Modifiability** | Adding a new biller integration or adapting to biller API changes must be isolated from unrelated modules. | 0 code changes required outside the Biller Integration module and configuration when adding a new biller, verified by file-diff inspection. |
| **NFR-05: Auditability** | Every money movement and administrative action must produce a traceable audit record capturing actor, timestamp, and reason. | 100% of money movements and admin actions have an audit record containing who, when, and why, verified by integration/audit tests. |
| **NFR-06: Testability** | Domain logic must be modular and covered by automated unit, integration, and hard-case tests integrated into CI. | ≥ 70% line coverage on domain logic and 100% pass rate on all 8 hard cases, automatically reported in the GitHub Actions CI pipeline. |
| **NFR-07: Financial Precision & Timeout SLA** | All monetary amounts must use exact decimal representation (never floating point), and live biller calls must enforce a strict timeout threshold before transitioning to Unknown. | 0 floating-point types used for money fields/calculations, and live biller timeout triggers at 10 seconds (with retries scheduled at 1, 5, and 15 minutes), verified by code review and automated timing/state tests. |



## 5. Ambiguities, Questions & Decisions

| ID | Ambiguity / Question Raised | Decision Made | Impact / Traceability |
| :--- | :--- | :--- | :--- |
| **DEC-01** | Should wallet balance be stored as a mutable cached balance field or derived from ledger entries? | Derive balances from ledger entries rather than relying on direct mutable balance variables. | Prevents balance drift and reinforces US-01, US-03, US-04, US-05, and NFR-01. |
| **DEC-02** | How should a payment behave when a biller call times out or returns an ambiguous result? | Transition the payment to Unknown (do not immediately refund or double-debit) and schedule retries at 1, 5, and 15 minutes. | Protects against premature refunds or duplicate charges during transient delays (US-11, US-13, NFR-03, NFR-07). |
| **DEC-03** | How are duplicate payment requests or repeated callbacks handled? | Require idempotency keys on payment requests and process duplicate callbacks idempotently. | Guarantees zero double charges on retries/duplicates (US-10, US-14, NFR-01). |
| **DEC-04** | Which numeric representation should be used for monetary amounts and calculations? | Use exact decimal representation only; prohibit floating-point types for monetary values or math. | Eliminates floating-point precision/rounding errors (US-04, US-16, NFR-07). |
| **DEC-05** | Which measurable targets define Phase 1 quality and CI verification? | Adopt the brief's NFR targets (0 double charges/negative balances, 100 payments/sec for 1 min, biller outage isolation, Biller Integration & config isolation, 100% auditability with who/when/why, and ≥ 70% domain logic line coverage in CI). | Establishes objective pass/fail criteria for Phase 1 and CI (NFR-01 through NFR-07). |

