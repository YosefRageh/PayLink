# PayLink Docker Deployment

## Prerequisites

- Docker Desktop with the Linux container engine and Docker Compose v2.
- A .NET 10 SDK for local development and tests.
- A local `.env` file beside `docker-compose.yml` containing the SQL Server password.
- For automatic deployment: an online Windows x64 self-hosted GitHub Actions runner with the `paylink-deploy` label, connected to the same Docker engine as the running containers.
- Repository Actions secret `PAYLINK_DB_PASSWORD`, containing the same SQL Server `sa` password used by the existing database.

Do not commit `.env` or real credentials.

## Local Docker Compose

From the repository root:

```powershell
docker compose config
docker compose up -d --build
docker compose ps
```

The API is exposed on port 8080. SQL Server uses port 1433 and persists data in the named volume `paylink-sqlserver-data`. The API applies EF Core migrations at startup when `Database:ApplyMigrations` is enabled in Compose.

## Health check

```powershell
Invoke-WebRequest http://localhost:8080/health -UseBasicParsing
Invoke-WebRequest http://localhost:8080/openapi/v1.json -UseBasicParsing
```

A healthy response indicates the API is available and can connect to its configured database.

## Logs

```powershell
docker compose logs --tail 100 paylink-api
docker compose logs --tail 100 sqlserver
```

## Automatic deployment

The `PayLink CI/CD` workflow runs on pushes to `main`:

1. A GitHub-hosted runner restores, formats, builds, tests, enforces the Domain coverage threshold, and builds/publishes the API image to GitHub Container Registry (GHCR).
2. The same tested image is exported as a short-lived `paylink-api-image` workflow artifact. The deployment job downloads this image archive and the deployment Compose file.
3. The deployment job runs on the Windows x64 self-hosted runner labelled `paylink-deploy`. It loads the image with `docker load`; the Windows deployment machine does not need to authenticate to GHCR or install Git.
4. The job checks the existing Docker network `assin_sda_default`, SQL Server container, and SQL Server network alias `sqlserver`.
5. Only the API container is replaced. The existing SQL Server container and `paylink-sqlserver-data` volume are not managed or removed by the deployment Compose file.
6. The workflow verifies `/health` and `/openapi/v1.json` after deployment.

The Windows deployment machine must remain powered on, connected to the internet, with Docker Desktop and the Actions runner process (`run.cmd`) running. If that runner is offline, the deployment job waits for a matching runner. Keep the repository Actions secret `PAYLINK_DB_PASSWORD` synchronized with that machine's SQL Server `sa` password.

For moving the persistent demo to a second laptop, follow [Laptop Demo Setup](laptop-demo-setup.md). The GitHub runner does not move with the source ZIP; manual Docker Compose on the laptop does not require a runner.

## Stop and rollback

For local development, stop the stack without deleting the database volume:

```powershell
docker compose down
```

For an application rollback, identify the last known-good revision in the GitHub web interface and create a reviewed revert pull request. Once the revert is merged to `main`, the CI/CD workflow builds and deploys the reverted API image. Verify `/health`, OpenAPI, and application logs.

The SQL Server named volume is retained by `docker compose down`. Do not use `docker compose down -v` unless intentionally deleting the database volume. Database schema changes may need a forward-fix migration rather than a destructive rollback.

## Deployment options comparison

| Option | Cost profile | Scaling | Operational risk |
|---|---|---|---|
| Local Docker Compose | Lowest direct infrastructure cost when using existing team hardware; requires a machine to remain available | Limited to the deployment machine's CPU, memory, and storage | The team manages availability, backups, updates, monitoring, and recovery |
| Managed application platform with managed SQL | Higher recurring or usage-based cost; less server administration | Easier application scaling and managed database growth | Less operating-system maintenance, but provider limits, configuration, and recurring cost must be monitored |
| Cloud VM running Docker Compose | VM, storage, bandwidth, and backup costs | Scaling requires resizing the VM or adding and managing more instances | The team remains responsible for OS patching, Docker, database operations, security, backups, and recovery |

## Deployment verification

After deployment, confirm the GitHub Actions deployment job succeeded, the API `/health` endpoint returns HTTP 200, the OpenAPI document is reachable at `/openapi/v1.json`, and SQL Server remains healthy. Review application logs before treating a deployment as successful.
