# PayLink Release Package

This package is based on the latest uploaded `PayLink-Latest-Full-Snapshot.zip`.

## Added for team reproducibility

- Added the missing root `docker-compose.yml` for the API + SQL Server stack.
- Added `start-paylink.ps1` to generate per-machine demo secrets, choose free ports, validate Compose, build/start the containers, wait for API health, and open the site.
- Added `stop-paylink.ps1` and `status-paylink.ps1`.
- Added `scripts/test-paylink.ps1` for local Release tests and the configured Domain coverage check.
- Added a safe sync script for copying the release into an existing Git working tree without copying `.env` or overwriting a dirty repository.
- Added root Arabic setup guide, security notes, team Git workflow, and release checklist.
- Updated deployment and demo smoke-test instructions to reference the single root Compose stack.
- Added Compose configuration validation to GitHub Actions.

## Validation performed while packaging

- 36 API routes counted statically (35 controller routes plus `/health`).
- Docker Compose and GitHub Actions YAML parsed successfully.
- All project references in the `.csproj` files resolve.
- Dockerfile COPY source paths resolve.
- Compose environment variables are all present in `.env.example`.
- JavaScript syntax check passed for `frontend/app.js` and `frontend/profile.js`.
- No committed `.env`, private-key file, or common GitHub/AWS token pattern was found in this package.

## Verification evidence from the developer's latest machine run

The developer reported:
- `dotnet test`: 142 passed, 0 failed.
- API build: pass.
- Docker stack: healthy.
- Website and API health: HTTP 200.
- Simulated wallet top-up: EGP 500 successful.
- ElectroCo payment: EGP 100 + EGP 2.50 fee completed.
- NetCo payment: EGP 50 + EGP 2.00 fee completed.
- NetCo reconciliation: 1 record matched, 0 discrepancies.

The packaging environment does not have the .NET SDK or Docker Engine, so the newly added PowerShell startup script and Compose stack were statically reviewed but not executed here. Run the one-command setup on a second clean device and verify the GitHub Actions run before calling the multi-device release independently validated.
