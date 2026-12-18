# Deployment Comparison — PayLink Phase 2

| Option | Cost | Scaling | Risk |
| :--- | :--- | :--- | :--- |
| Local (Docker Compose) | $0/month | Single machine only | High for real money (host downtime, no managed backups or public TLS) |
| Cloud Option A: Managed PaaS + Managed DB | ~$25–$60/month | Horizontal app scaling + managed DB upgrades | Lowest (automated backups, health checks, built-in HTTPS) |
| Cloud Option B: Cloud VM (Docker) | ~$10–$25/month | Manual resize; proxy needed for scale-out | Medium (24/7 uptime, but team manages OS patches, firewall, SSL, backups) |

Recommendation:
- Phase 2 dev, CI, and demo: Local Docker Compose (start-paylink.ps1, SQL Server 2022 on 11433, API/frontend on 18080).
- Production launch: Managed PaaS + Managed DB to protect ledger history and uptime.
