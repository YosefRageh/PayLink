# Deployment and local development

## Windows quick start

Prerequisites:
- Windows 10/11
- Docker Desktop using the Linux container engine
- Internet connection on first run so Docker can download the SQL Server and .NET images
- Git to clone the repository
- .NET 10 SDK only if running tests locally (not required to run the containers)

From the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\start-paylink.ps1
```

The script creates a local `.env` on first run with randomly generated demo-only credentials and unique names for the Compose project and SQL data volume. The `.env` file is ignored by Git. It selects available API and SQL host ports, validates the Compose file, builds the API image, starts SQL Server, waits for the database health check and API `/health`, and opens the website.

Normally the website is `http://localhost:18080`; if that port is already in use, the script chooses another available port and prints the exact URL.

## Lifecycle commands

Check the stack:

```powershell
.\status-paylink.ps1
```

Stop without deleting the database:

```powershell
.\stop-paylink.ps1
```

Start again:

```powershell
.\start-paylink.ps1
```

The stop script uses `docker compose stop`. It does not remove containers or the SQL Server volume. Do not run `docker compose down -v` unless intentionally deleting the local demo database.

## Services and persistence

- `api`: ASP.NET Core API and static frontend, built from the repository `Dockerfile`.
- `sqlserver`: SQL Server 2022 Developer Edition.
- EF Core migrations are applied at API startup (`Database:ApplyMigrations=true`).
- The API seeds the four built-in biller services and default platform settings when they are missing.
- SQL data is stored in a named Docker volume. Each clone generates a unique project and volume name in its local `.env`, so it does not collide with another project copy on the same machine.
- Ports bind to `127.0.0.1` only. The demo API and SQL Server are not exposed to the local network.

The SQL Server host port is available for local tools if needed. The API connects to SQL Server over the private Compose network using the service name `sqlserver`.

## Secrets

The local start script creates the SQL password, Admin API key, TopUpNet mock callback secret, and ElectroCo mock signing secret. They are local demo values, not real payment-provider tokens.

Never commit `.env`. See `SECURITY.md`. Real production credentials, if real providers are integrated in a future version, belong in GitHub Actions Secrets or a proper secret manager.

## Run tests locally

Install the .NET 10 SDK, then run:

```powershell
.\scripts\test-paylink.ps1
```

or:

```powershell
dotnet test PayLink/PayLink.slnx -c Release
```

The GitHub Actions workflow runs restore, formatting verification, Release build, tests with coverage, the 70% Domain coverage gate, Compose configuration validation, and Docker image build.

## Troubleshooting

- **Docker engine unavailable:** open Docker Desktop and wait for `Engine running`.
- **First startup is slow:** SQL Server and .NET base images may need downloading; wait for the script's health result.
- **Port conflict:** the first run chooses free ports. If a later unrelated service takes a saved port, stop that service or edit the corresponding `PAYLINK_API_PORT` / `PAYLINK_SQL_PORT` entries in local `.env`.
- **Migration failure:** inspect `docker compose --project-name <PAYLINK_PROJECT_NAME> --env-file .env -f docker-compose.yml logs --tail 100 api`. Do not delete the volume as a first response.
- **Database reset:** the named volume intentionally preserves data. Removing it deletes all local demo accounts and payments; only do this with explicit intent.

## Deployment limitations

This is a coursework/demo setup. Biller adapters, top-ups, and notifications are simulations. Registration is not protected by a full authentication system. Do not expose this application to the public internet or use real customer or payment data.
