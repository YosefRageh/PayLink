# PayLink Laptop Demo Setup

This guide prepares a second Windows laptop to run PayLink independently of the desktop currently hosting the self-hosted GitHub Actions runner.

## 1. What must move to the laptop?

| Item | How it gets to the laptop |
|---|---|
| Source code, Dockerfile, Compose files, migrations, tests, and documentation | Download the repository ZIP from GitHub |
| Docker images and .NET runtime/build layers | Docker downloads/builds them when Compose starts |
| SQL Server database records | Optional SQL Server backup file (`.bak`); the Docker volume itself is not part of the repository |
| Local database password | Create a laptop-local `.env` file; do not copy it into GitHub |
| GitHub self-hosted runner | Not needed for a manual Docker Compose demo; a runner is tied to the machine where it is registered |

The current biller adapters are simulated/local implementations. Notifications are logged locally; no production biller, SMS, or push-provider credentials are needed for the documented local Compose demo.

## 2. Prepare Windows and Docker

1. Sign in to the private repository: https://github.com/YosefRageh/PayLink
2. Select **Code → Download ZIP** on the `main` branch.
3. Extract the ZIP to a simple path, for example `C:\PayLink`.
4. Install and start Docker Desktop. Use the **Linux containers** engine and make sure Docker Compose v2 works.
5. Open PowerShell in the extracted repository root (the folder containing `docker-compose.yml`).

A .NET 10 SDK is only needed when running .NET commands directly on the laptop. It is not required for the Docker Compose route because the Dockerfile uses the .NET 10 SDK/runtime images.

## 3. Create the laptop-local database secret

Run:

```powershell
Copy-Item .env.example .env
notepad .env
```

Replace the sample `PAYLINK_DB_PASSWORD` value with a strong unique password that meets SQL Server password complexity requirements. Save the file.

The same value is used by the SQL Server container and the API connection string. The `.env` file is ignored by Git and must remain on the laptop only.

## 4. Start the full stack

From the repository root:

```powershell
docker compose config --quiet
docker compose up --build -d
docker compose ps
```

The first run downloads the SQL Server image and builds the API image, so it needs an internet connection and may take longer than later starts. The Compose file starts both `paylink-sqlserver` and `paylink-api`. The API applies the checked-in EF Core migrations when it starts with the configured `Database:ApplyMigrations` setting.

Verify the API:

```powershell
Invoke-WebRequest http://localhost:8080/health -UseBasicParsing
Invoke-WebRequest http://localhost:8080/openapi/v1.json -UseBasicParsing
```

Open these URLs in a browser:

- API health: http://localhost:8080/health
- OpenAPI JSON: http://localhost:8080/openapi/v1.json

For troubleshooting:

```powershell
docker compose ps
docker compose logs --tail 100 sqlserver
docker compose logs --tail 100 paylink-api
```

## 5. What happens to the database?

A fresh laptop deployment creates a new named volume called `paylink-sqlserver-data`. EF Core migrations create the database schema, but an empty volume does **not** contain the test/customer/payment records from the desktop computer.

There are two choices:

- **Fresh demo database:** use the new volume and create the required demo records through the API. This is the simplest and safest option when existing records are not needed.
- **Same demo records:** make a SQL Server database backup of `PayLinkDb` on the desktop, copy the resulting `.bak` file to the laptop using an encrypted USB drive or another private transfer method, then restore it into the laptop SQL Server container. Do not upload the backup to the Git repository or include it in a public link.

A SQL Server database backup is portable; copying Docker Desktop's internal volume/data directories between computers is not the recommended transfer method. The backup/restore must be completed while the target SQL Server container is running and before the demo uses the restored database. The SQL Server `sa` password on the laptop is configured independently in its local `.env`.

## 6. Stop and preserve the demo data

To stop the stack while keeping the named database volume:

```powershell
docker compose stop
```

To start it again:

```powershell
docker compose start
```

Do **not** run `docker compose down -v` unless you intentionally want to delete the laptop's database volume and all records stored in it.

## 7. Does the GitHub Actions runner move too?

No. The current self-hosted runner named `DESKTOP-GFIFND1` is registered to the desktop computer. Downloading the repository ZIP does not move that runner.

For the presentation, the laptop can run the full stack manually using the Compose commands in section 4; no self-hosted runner or Git installation is required.

If GitHub Actions must deploy automatically to the laptop, register a new self-hosted runner on the laptop and give it a unique custom label. Then update the deployment workflow's `runs-on` label to that unique laptop label. Do not leave both desktop and laptop runners with the same deployment label unless either machine is an acceptable deployment target.

## 8. Presentation-day checklist

- Docker Desktop is open and using Linux containers.
- The repository is extracted and `.env` exists locally.
- `docker compose ps` shows both services running.
- `/health` returns HTTP 200.
- `/openapi/v1.json` opens successfully.
- Demo records are present (freshly created or restored from the approved backup).
- The laptop is connected to power and has a working internet connection for first-time image downloads.
