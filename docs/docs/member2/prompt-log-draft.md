# Prompt log – Member 2 (DRAFT: rewrite in your own words, with your real prompts)

> The brief says the log must be honest. The rows below describe real AI mistakes that happened while this code was built.
> Replace "Prompt" with the exact prompt you used and the tool name with the tool you used. Delete any row that did not happen to you.

| Date | Author | Stage | Tool and model | Prompt | Summary of answer | Verdict and why |
|---|---|---|---|---|---|---|
| 2026-12-16 | Member 2 | Implementation | (tool name) | (your prompt) | First implementation written in C++ | **Rejected**: the team stack is C# / .NET 10 (visible in the repository). Re-prompted with the project structure (`PayLink.Domain`, `PayLink.Application`, `PayLink.Tests`) and got C#. Lesson: give the AI the real repository structure first. |
| 2026-12-16 | Member 2 | Tests (fees) | (tool name) | (your prompt) | Test cases for the mobile fee 1.5% | **Fixed**: one expected value was wrong (133.40 EGP gives 2.00, not 2.01). Checked by hand: 13340 piasters x 1.5% = 200.1 piasters. |
| 2026-12-16 | Member 2 | Design (ledger) | (tool name) | (your prompt) | Ledger design from ADR-001 had only CREDIT/DEBIT | **Fixed**: no way to show the held balance. Added a `Bucket` (Available / Held) to every entry. |
| 2026-12-16 | Member 2 | Tests (concurrency) | (tool name) | (your prompt) | Concurrency test that blocks on tasks | **Fixed**: xUnit analyzers warn about blocking waits; rewrote the tests as `async Task` with `await Task.WhenAll`. |
| 2026-12-16 | Member 2 | Tests (style) | (tool name) | (your prompt) | `Assert.Equal(true, ...)` and `Assert.Equal(1, list.Count)` | **Fixed**: replaced by `Assert.True` and `Assert.Single` (analyzer rules xUnit2004 / xUnit2013). |

> Only add a "rejected" row when the AI really suggested something and you really turned it down. The brief needs at least 5 new entries in Phase 2, including 5 suggestions you rejected or fixed: keep working with your own AI tool and log those honestly.
