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

Stop the stack without deleting the database volume:

```powershell
docker compose down
```

For an application rollback, identify the last known-good revision in the GitHub web interface, create a reviewed revert pull request, and deploy the approved revision. Rebuild the API stack and verify `/health` and OpenAPI after rollback.

The SQL Server named volume is retained by `docker compose down`. Do not use `docker compose down -v` unless intentionally deleting the database volume. Database schema changes may need a forward-fix migration rather than a destructive rollback.

## CI
GitHub Actions restores, formats, builds, tests with Cobertura coverage, enforces
the configured Domain coverage threshold, and builds the API Docker image.
A self-hosted runner and GitHub repository protection settings require separate
configuration in GitHub.

## Deployment Options Comparison

| Option | Cost profile | Scaling | Operational risk |
|---|---|---|---|
| Local Docker Compose | Lowest direct infrastructure cost when using existing team hardware; requires a machine to remain available | Limited to the deployment machine's CPU, memory, and storage | The team manages availability, backups, updates, monitoring, and recovery |
| Managed application platform with managed SQL | Higher recurring or usage-based cost; less server administration | Easier application scaling and managed database growth | Less operating-system maintenance, but provider limits, configuration, and recurring cost must be monitored |
| Cloud VM running Docker Compose | VM, storage, bandwidth, and backup costs | Scaling requires resizing the VM or adding and managing more instances | The team remains responsible for OS patching, Docker, database operations, security, backups, and recovery |

### Current Deployment Target

The currently verified deployment target is local Docker Compose, with the API and SQL Server running as separate services. The SQL Server data volume is persistent.

### Automatic Deployment Status

The existing `PayLink CI` workflow runs on a GitHub-hosted runner and validates/builds the application image; it does not deploy to the local Docker host. Automatic deployment to a team machine requires an online Windows x64 self-hosted runner on that machine and the repository Actions secret `PAYLINK_DB_PASSWORD`. The deployment workflow is only added when both prerequisites are confirmed. The deployment machine must remain powered on and connected for automatic deployment to run.

### Deployment Verification

After deployment, verify the API `/health` endpoint, the OpenAPI document at `/openapi/v1.json`, and the SQL Server container health. Review application logs before treating a deployment as successful.
