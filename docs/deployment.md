# PayLink Docker Deployment

## Prerequisites
- Docker Desktop with the Linux container engine.
- A .NET 10 SDK for local development and tests.
- A `PAYLINK_DB_PASSWORD` environment variable.

## Configure the database password
Create a `.env` file beside `docker-compose.yml` containing:

```text
PAYLINK_DB_PASSWORD=ReplaceWithAStrongLocalPassword
```

Do not commit `.env` or real credentials.

## Start the stack
From the repository root:

```powershell
docker compose config
docker compose up -d --build
docker compose ps
```

The API is exposed on port 8080. The SQL Server container uses port 1433.
The API applies EF Core migrations at startup when `Database:ApplyMigrations` is enabled in Compose.

## Health check
```powershell
Invoke-WebRequest http://localhost:8080/health -UseBasicParsing
```

A healthy response indicates the API can connect to its configured database.

## Logs
```powershell
docker compose logs --tail 100 paylink-api
docker compose logs --tail 100 sqlserver
```

## Stop and rollback
```powershell
docker compose down
```

To restore a previous version, check out the desired known-good Git commit and rebuild:

```powershell
git checkout <known-good-commit>
docker compose up -d --build
```

This rebuild-based rollback requires the previous source revision to remain available.
The SQL Server named volume is retained by `docker compose down`; do not use `-v`
unless intentionally deleting the database volume.

## CI
GitHub Actions restores, formats, builds, tests with Cobertura coverage, enforces
the configured Domain coverage threshold, and builds the API Docker image.
A self-hosted runner and GitHub repository protection settings require separate
configuration in GitHub.