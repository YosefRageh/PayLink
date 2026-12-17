# PayLink

PayLink is a digital wallet and bill-payment backend built with ASP.NET Core and .NET 10. It supports wallet ledger operations, payment processing, idempotency, service-fee calculation, and multiple biller integration adapters.

## Architecture

The solution follows a Layered Monolithic Architecture:

- **PayLink.API** – HTTP endpoints, application startup, and dependency injection.
- **PayLink.Application** – payment workflows, fee calculation, callback handling, and settlement export.
- **PayLink.Domain** – payment and wallet entities, ledger operations, and business rules.
- **PayLink.Infrastructure** – database persistence and biller/notification implementations.
- **PayLink.Tests** – automated domain, application, and infrastructure tests.

## Main Implemented Capabilities

- Payment lifecycle and validated state transitions.
- Idempotency key handling for payment requests.
- Wallet available and held balances derived from ledger entries.
- Hold, capture, and release operations.
- Configurable service-fee calculation and promotional fee rules.
- Biller adapter implementations for ElectroCo, AquaCo, TopUpNet, and NetCo.
- TopUpNet asynchronous callback handling with duplicate-outcome protection.
- Timeout handling and retry scheduling for uncertain payments.
- CSV export of completed NetCo payments.
- Logging-based payment notifications.

**Integration note:** Current biller adapters use simulated/local implementations; they are not production connections to external biller APIs. A background retry worker periodically checks the status of uncertain payments without blindly resubmitting payment requests. Notifications are logged locally; an external SMS or push provider is not configured.

## Prerequisites

- .NET 10 SDK
- Docker Desktop
- SQL Server 2022 when running with the database

## Running with Docker Compose

Create a `.env` file in the repository root:

```env
PAYLINK_DB_PASSWORD=YourStrongPassword
```

Do not commit the `.env` file or expose its secrets.

Run:

```bash
docker compose up --build -d
```

The API will be available at:

- API: http://localhost:8080
- OpenAPI JSON: http://localhost:8080/openapi/v1.json

Stop the containers:

```bash
docker compose stop
```

## Running Locally

```bash
dotnet restore PayLink/PayLink.slnx
dotnet run --project PayLink/src/PayLink.API/PayLink.API.csproj
```

Configure the database connection string and required callback secret through the appropriate application configuration or environment variables before using those features.

## Running Tests

```bash
dotnet test PayLink/PayLink.slnx -c Release
```

The test project covers domain behavior, payment processing, fee calculation, retry policy, callbacks, settlement export, and infrastructure behavior.

## Continuous Integration

GitHub Actions workflow: `.github/workflows/dotnet.yml`

The workflow performs:

1. Dependency restoration.
2. Formatting verification.
3. Release build.
4. Automated tests with code coverage collection.
5. Docker image build.
6. Coverage artifact upload.

The workflow runs on pushes and pull requests targeting `main`.

## Documentation

Project documentation and design diagrams are available in the `docs/` directory:

- `docs/architecture.md`
- `docs/requirements.md`
- `docs/prompt-log.md`

## Latest Local Verification

The latest recorded Release validation completed successfully:

- Formatting verification passed.
- Release build completed with zero warnings and zero errors.
- 111 automated tests passed.
- Domain Logic line coverage was 88.88%, above the configured 70% threshold.

For later commits, use the corresponding GitHub Actions run and its uploaded coverage artifact as the authoritative result.

