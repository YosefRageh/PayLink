# PayLink — Phase 2 Final Report

## 1. Project Summary

PayLink is a digital-wallet and bill-payment simulation built with ASP.NET Core / .NET 10, Entity Framework Core, SQL Server 2022, Docker Compose, and a static web frontend. In Phase 2, we focused on reproducible local deployment, biller isolation, reliable outbox/retry processing, and automated CI checks.

## 2. Architecture Overview

We used a **Layered Monolithic Architecture** to provide clear separation of responsibilities while keeping development and deployment straightforward:

* **API Layer (`PayLink.API`):** ASP.NET Core API (35 controller routes plus `/health`) and static-file hosting for the frontend.
* **Application Layer (`PayLink.Application`):** Application workflows, use cases, and service interfaces.
* **Domain Layer (`PayLink.Domain`):** Core business entities, payment states, validation rules, and append-only ledger logic.
* **Infrastructure Layer (`PayLink.Infrastructure`):** SQL Server persistence, EF Core migrations, mock biller adapters (`ElectroCo`, `NetCo`, `AquaCo`), outbox/retry tables, and local notification logging.
* **Tests Layer (`PayLink.Tests`):** Automated tests verifying domain, application, and infrastructure behavior.
* **Frontend (`frontend/`):** Customer-facing web interface served on `http://localhost:18080`.

### Design Patterns & Approaches

* **Adapter Pattern:** Isolates external biller communication protocols and response formats behind a common interface.
* **Resolver / Simple Factory:** Selects the appropriate biller adapter based on service ID in one place.
* **Repository Pattern:** Separates persistence operations from application workflows.
* **State Machine:** Enforces valid payment status transitions across the payment lifecycle.
* **Transactional Outbox Pattern:** Persists notification events alongside payment changes inside the same database transaction for background dispatch.
* **Retry Policy Object:** Centralizes request timeouts and retry schedules for biller calls.

## 3. Key Architecture Decisions

* **ADR-001 (Append-Only Ledger):** Uses immutable ledger entries, exact decimal types, and idempotency keys for auditable balance changes and safe retries.
* **ADR-002 (Biller Adapter Boundary):** Wraps providers (`ElectroCo`, `NetCo`, `AquaCo`) behind isolated adapters so changes stay localized.
* **ADR-003 (Transactional Notification Outbox):** Uses SQL-backed outbox and retry tables so notification or transient biller issues do not corrupt payment state.
* **ADR-004 (Layered Monolith & SQL Server):** Standardizes on a layered monolith with SQL Server 2022 instead of microservices overhead.

## 4. Local Setup & Deployment

Root `docker-compose.yml` runs two services: `sqlserver` (`mcr.microsoft.com/mssql/server:2022-latest` on `localhost:11433` with volume `paylink-sql-data`) and `api` (port `18080`, automatic EF migrations, `/health` check). On Windows, `start-paylink.ps1` generates local demo secrets in `.env`, picks free ports, starts the containers, waits for health checks, and opens the browser. `stop-paylink.ps1` and `status-paylink.ps1` manage stopping and status checks.

### Deployment Comparison

| Option | Cost | Scaling | Risk |
| :--- | :--- | :--- | :--- |
| Local (Docker Compose) | \$0/month | Single machine only | High for real money (host downtime, no managed backups or public TLS) |
| Cloud Option A: Managed PaaS + Managed DB | \~\$25–\$60/month | Horizontal app scaling + managed DB upgrades | Lowest (automated backups, health checks, built-in HTTPS) |
| Cloud Option B: Cloud VM (Docker) | \~\$10–\$25/month | Manual resize; proxy needed for scale-out | Medium (24/7 uptime, but team manages OS patches, firewall, SSL, backups) |

**Recommendation:**

* Phase 2 dev, CI, and demo: Local Docker Compose (`start-paylink.ps1`, SQL Server 2022 on `11433`, API/frontend on `18080`).
* Production launch: Managed PaaS + Managed DB to protect ledger history and uptime.

## 5. Quality Attributes

* **Performance:** Keeps payment endpoints responsive by offloading notifications and reconciliation via the SQL outbox and enforcing timeouts on external biller calls. Trade-off: minor delay before notifications and reconciliation reflect new payments.
* **Availability:** Protects against lost events and duplicate charges using idempotency keys, append-only ledger records, `AddOutboxMessages.sql`, `AddPaymentRetrySchedules.sql`, and `/health` checks. Trade-off: retries must be bounded to avoid overloading degraded billers.
* **Modifiability:** Separates responsibilities across `PayLink.API`, `PayLink.Application`, `PayLink.Domain`, and `PayLink.Infrastructure` with per-provider adapters for `ElectroCo`, `NetCo`, and `AquaCo`. Trade-off: more files and indirection than a single service.

## 6. Testing & CI/CD

* Local tests run with `.\scripts\test-paylink.ps1` or `dotnet test PayLink/PayLink.slnx -c Release`.
* Latest local developer run: **142 passed, 0 failed**.
* GitHub Actions (`.github/workflows/dotnet.yml`) runs on pushes and PRs to `main`: restores packages, checks formatting (`dotnet format --verify-no-changes`), builds in Release, runs tests with Cobertura coverage, enforces a **70% Domain line-coverage threshold**, validates `docker-compose.yml`, and builds the API Docker image.

## 7. Known Limitations

PayLink is a coursework simulation, not a production financial system: registration has no password-based authentication yet, biller connections and card top-ups are mocks, and notifications are logged locally instead of sent by SMS/push.
