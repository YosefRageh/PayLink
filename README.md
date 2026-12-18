# PayLink

PayLink is a coursework digital-wallet and bill-payment simulation built with ASP.NET Core / .NET 10, Entity Framework Core, SQL Server, Docker Compose, and a static web frontend.

## Run the complete application on Windows

**Prerequisites:** Git (to clone), Docker Desktop with the Linux container engine, and an internet connection for the first image/package download. The .NET 10 SDK is only required to run tests locally; it is not required to run the Dockerized application.

1. Clone the repository:
   ```powershell
   git clone https://github.com/YosefRageh/PayLink.git
   cd PayLink
   ```
2. Open Docker Desktop and wait until the Engine is running.
3. Run:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\start-paylink.ps1
   ```
4. The script creates a local `.env` with random demo secrets, validates Compose, builds the API image, starts SQL Server, waits for migrations and the API health check, then opens the browser.

The script selects free local ports when creating a new `.env`. Its summary shows the exact website URL, normally `http://localhost:18080`.

### Stop and restart

Stop without deleting data:
```powershell
.\stop-paylink.ps1
```

Start again:
```powershell
.\start-paylink.ps1
```

Check status:
```powershell
.\status-paylink.ps1
```

**Do not run `docker compose down -v` unless you intentionally want to delete the local database volume.** The normal stop script does not delete it.

## What is included

- `frontend/` – customer-facing web interface.
- `PayLink/src/PayLink.API/` – ASP.NET Core API and static-file hosting.
- `PayLink/src/PayLink.Application/` – application workflows and interfaces.
- `PayLink/src/PayLink.Domain/` – entities, value rules, payment states, and ledger logic.
- `PayLink/src/PayLink.Infrastructure/` – SQL Server persistence, EF Core migrations, biller adapters, and notifications.
- `PayLink/tests/` – automated tests.
- `docker-compose.yml` and `Dockerfile` – reproducible local stack.
- `start-paylink.ps1`, `stop-paylink.ps1`, `status-paylink.ps1` – Windows setup and lifecycle scripts.
- `.github/workflows/dotnet.yml` – CI build, formatting, tests, coverage gate, and Docker image build.
- `docs/` – requirements, API routes, architecture, ADRs, diagrams, patterns, and demo guide.

## Local demo configuration

On first startup, `start-paylink.ps1` generates `.env` locally. It creates unique demo-only values for:
- SQL Server SA password
- Admin API key
- TopUpNet callback secret
- ElectroCo mock signing secret
- local Compose project name and SQL Server volume name

The `.env` file is ignored by Git. Do not commit it. Do not share the generated local admin key publicly. To inspect it locally for an admin API call, read the `PAYLINK_ADMIN_API_KEY` line from `.env`.

No real third-party API tokens are required because the biller integrations are local mocks. If real provider credentials are introduced later, put them in GitHub Actions Secrets or a secret manager rather than Git.

## Demo flows

1. Create a customer in **My wallet**. A wallet is created automatically.
2. Use **Simulate verification** to upgrade the demo account.
3. Add simulated funds (for example EGP 500 using **Simulated card**).
4. Pay an ElectroCo bill (example: EGP 100; EGP 2.50 fee; EGP 102.50 total).
5. Pay a NetCo bill (example: EGP 50; EGP 2.00 fee; EGP 52.00 total).
6. Use the generated CSV settlement file in **NetCo Reconciliation** to verify a matching record.
7. Exercise failed-payment/hold-release and support refund workflows using the demo guide and API documentation.

All amounts and provider responses are simulated. Top-ups do not charge a real card or accept real cash. Provider adapters are mocks, and notification delivery is logged locally rather than sent to an SMS/push provider.

## Tests

With the .NET 10 SDK installed:
```powershell
.\scripts\test-paylink.ps1
```

or:
```powershell
dotnet test PayLink/PayLink.slnx -c Release
```

The latest source snapshot was verified on the developer's machine with **142 tests passing and 0 failing**. The API and frontend were also verified with HTTP 200, and successful demo payments plus a one-record NetCo reconciliation were exercised locally. Run the tests and GitHub Actions again after any new changes; CI status is not implied by this local result.

## CI/CD

GitHub Actions runs on pushes and pull requests targeting `main`. It restores, verifies formatting, builds, runs tests with Cobertura coverage, checks the configured 70% Domain line-coverage threshold, validates Docker Compose, and builds the API image.

Configure branch protection in GitHub repository settings (require CI checks and PR review) separately; repository settings cannot be committed as source files.

## Architecture and documentation

See:
- `docs/architecture.md`
- `docs/requirements.md`
- `docs/api-endpoints.md`
- `docs/hard-case-coverage.md`
- `docs/patterns.md`
- `docs/adr/`
- `docs/design/`
- `docs/demo-smoke-test.md`
- `docs/release-checklist.md`
- `docs/team-workflow.md`
- `README-AR.md` (Arabic setup guide)
- `SECURITY.md`
- `RELEASE-NOTES.md`
- `scripts/sync-release-to-existing-repo.ps1` (safe copy into an existing local Git working tree)
- `docs/deployment.md`
- `SECURITY.md`
- `RELEASE-NOTES.md`
- `scripts/sync-release-to-existing-repo.ps1` (safe copy into an existing local Git working tree)

## Important limitations

This is a coursework/demo system, not a production financial service. Registration currently has no password-based authentication. Biller connections, wallet funding, and notifications are simulations. Do not expose it publicly or use real customer/payment data.
