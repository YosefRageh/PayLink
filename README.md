
# PayLink

PayLink is a bill payment and digital wallet system designed to support secure transactions, wallet management, and integration with multiple service providers.

## Project Structure

    PayLink/
    ├── src/
    │   ├── PayLink.API/
    │   ├── PayLink.Application/
    │   ├── PayLink.Domain/
    │   └── PayLink.Infrastructure/
    └── tests/
        └── PayLink.Tests/

## Prerequisites

- .NET 10 SDK
- Docker Desktop
- SQL Server 2022 (for database development)

## Running with Docker

From the repository root, run:

```bash
docker compose up --build -d
```

The API will be available at:

- API: http://localhost:8080
- OpenAPI JSON: http://localhost:8080/openapi/v1.json

To stop the containers:

```bash
docker compose stop
```

## Running Locally

```bash
dotnet run --project PayLink/src/PayLink.API/PayLink.API.csproj
```

## Running Tests

```bash
dotnet test PayLink/PayLink.slnx
```

## Continuous Integration

GitHub Actions automates:

- Dependency restoration
- Solution build
- Automated test execution

Workflow file: `.github/workflows/dotnet.yml`

The workflow runs on pushes to the configured branches and pull requests targeting `main`.

## Documentation

Project documentation and design diagrams are available in the `docs/` directory.

## Current Development Status

The project setup, Docker configuration, testing foundation, and CI workflow have been established. Application features and database integration are still under development.
