# 🤖 PayLink - AI Prompt Log

<!-- TODO (All Team Members):

1. Record AI prompts used during Phase 1.
2. Include the date and author of each entry.
3. Identify the project stage and AI tool/model used.
4. Record the original prompt.
5. Summarize the AI-generated response.
6. Evaluate the response critically.
7. Mark each suggestion as Accepted, Fixed, or Rejected.
8. Explain why the suggestion was accepted, fixed, or rejected.
9. Include at least 5 prompt log entries.
10. Include at least 2 cases where an initial AI answer was incorrect
    and the prompt was improved to obtain a better result.
11. Ensure all team members contribute their own entries.

-->

## Prompt Log Entries

| Date | Author | Stage | Tool/Model | Prompt | Summary | Verdict & Reason |
|------|--------|-------|------------|--------|---------|------------------|
| 2026-11-23 | Esraa Hossam | Problem Summary & Stakeholders | AI Assistant | Act as a Requirements & Product Lead for PayLink, an Egyptian digital wallet and bill-payment platform (like Fawry or Vodafone Cash). Write a clear problem summary covering ledger-based financial correctness, limits/fees/commissions, multi-biller integration (ElectroCo, AquaCo, TopUpNet, NetCo), and resilience, plus a table of 7 stakeholders: Customer, Agent, Support Staff, Admin, Billers, Management, and Regulators. | Generated the PayLink problem summary and a 7-row stakeholder table covering roles and primary needs/concerns. | Fixed & Accepted — clarified slight overlap between Support Staff and Admin so each role's exact responsibilities and concerns were distinct. |
| 2026-11-23 | Esraa Hossam | User Stories & Acceptance Criteria | AI Assistant | Write at least 25 user stories (as required by the assignment) for PayLink Phase 1 with Given/When/Then acceptance criteria and Must/Should/Could priorities, covering wallet/ledger rules, bill inquiry and payment, idempotency, Unknown state with 1, 5, and 15 minute retries after a 10-second timeout, duplicate callbacks, fees with promotions, 40% agent commission, 5 payments in 60 seconds velocity block (10 minutes), audit logs, daily reconciliation, refunds, and daily totals. | Generated 28 user stories (`US-01`–`US-28`) with priorities and acceptance criteria covering core wallet, payment, fraud/limit, integration, and operational flows. | Fixed & Accepted — exceeded the 25-story minimum (28 stories) and tightened general `Then` clauses with exact figures and testable conditions. |
| 2026-11-23 | Esraa Hossam | Non-Functional Requirements | AI Assistant | Define at least 6 measurable NFRs (as required by the assignment) for PayLink Phase 1 covering Correctness, Performance, Resilience, Modifiability, Auditability, Testability, and Financial Precision & Timeout SLA, including exact targets and verification methods (0 double charges/negative balances, ≥ 100 payments/sec for 1 minute, biller outage isolation, 0 code changes outside Biller Integration and config when adding a biller, 100% audit records with who/when/why, ≥ 70% domain logic coverage + 100% pass on 8 hard cases in CI, exact decimal only, and 10s timeout with 1/5/15-minute retries). | Generated 7 measurable NFRs (`NFR-01`–`NFR-07`) with targets and verification methods across all requested quality attributes. | Accepted — exceeded the 6-NFR minimum (7 NFRs) and captured all required SLA and financial precision targets accurately. |
| 2026-11-23 | Esraa Hossam | Ambiguities & Decisions | AI Assistant | Identify key ambiguities or open questions in PayLink Phase 1 and pair each with a clear decision covering ledger-derived balances, Unknown state with 1, 5, and 15 minute retries on timeout/ambiguous responses, idempotency keys and duplicate callbacks, exact decimal arithmetic instead of floating-point, and measurable Phase 1/CI targets. | Drafted 5 key design/requirements decisions (`DEC-01`–`DEC-05`) paired with open questions and traceability links. | Fixed & Accepted — completed missing `US` and `NFR` links in the Impact/Traceability column across rows. |
| 2026-11-23 | Esraa Hossam | Traceability & Formatting Review | AI Assistant | Review my PayLink Phase 1 sections (Problem Summary, Stakeholders, 28 User Stories, 7 NFRs, and 5 Decisions) to ensure traceability links to user stories and NFRs are complete and the Markdown structure is clean for submission. | Reviewed all five sections for traceability completeness and Markdown layout readiness prior to submission. | Accepted — produced a solid review draft and verified alignment with project requirements. |
| 2026-11-25  | Salma Osama | Database ER Diagram | AI Assistant | Draw Database ER Diagram | Generated 13 tables, which meets the "at least 10" rule | Fixed and accepted -- Added tables and now it's 15 tables as the checklist asks for idempotency and holds. |
| 2026-11-25  | Salma Osama  | Pay Bill Sequence Diagram | AI Assistant | Help with the Pay Bill Sequence Diagram | Generated one sequence covering duplicate key, fraud reject, no funds, success, biller refusal and timeout | Fixed and Accepted --I've updated sequence pay bill so it covers every item on the checklist and added Ledger database life line. |
| 2026-11-25  | Salma Osama  | Pay Bill Sequence Diagram | AI Assistant | Check the notification failure note | Created note says an SMS failure never changes the payment state | Accepted. |
| 2026-11-25  | Salma Osama  | Use Case Diagram | AI Assistant | Check if the use case follows the checklist | It made sure everything internal sits inside a "PayLink System" rectangle, and the external actors sit outside it | Accepted |
| 2026-11-25  | Salma Osama  | Refund Sequence Diagram | AI Assistant | Verify payment eligibility for refund | It corrected the refund and made it ignored and logged, so there is no double credit when the status is completed -> refunded. | Accepted. | 
