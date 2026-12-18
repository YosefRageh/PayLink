# Final release checklist

## Source and reproducibility
- [ ] Confirm the repository contains the API, Application, Domain, Infrastructure, Tests, frontend, migrations, Dockerfile, and `docker-compose.yml`.
- [ ] Confirm `.env` is ignored by Git and `.env.example` contains placeholders only.
- [ ] Confirm no local database backup, `.bak`, `.log`, `bin`, `obj`, or `.git` internals are committed.
- [ ] Confirm a fresh clone can run `start-paylink.ps1` with Docker Desktop and internet access, without requiring a locally installed .NET SDK.

## Local verification
- [x] Latest uploaded source snapshot was reported by the developer as 142 tests passed, 0 failed.
- [x] The developer reported API health HTTP 200 and website HTTP 200 after the recent wallet/payment/UI fixes.
- [x] The developer exercised a successful EGP 500 simulated top-up.
- [x] The developer exercised a successful EGP 100 ElectroCo payment (EGP 2.50 fee).
- [x] The developer exercised a successful EGP 50 NetCo payment (EGP 2.00 fee).
- [x] The developer exercised a one-record NetCo reconciliation (1 matched, 0 discrepancies).
- [ ] Run the new one-command setup on a second clean team device.
- [ ] Run and inspect the GitHub Actions workflow after pushing the release.

## Coursework limitations to state accurately
- Biller integrations are local mocks, not real provider connections.
- Card/agent-cash top-ups are simulated and do not move real funds.
- Notifications are logged locally; external SMS/push delivery is not configured.
- Registration does not provide a full authentication/identity system.
- Refund approval is API-driven in this version; do not claim that a dedicated refund approval screen exists.
- Reconciliation compares supplied settlement CSV records with PayLink records; it reports discrepancies and does not automatically change payment states or balances.
