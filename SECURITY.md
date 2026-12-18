# Security and secrets

PayLink in this repository is a coursework/demo simulation. It does not connect to real payment providers, does not charge real cards, and does not send real SMS or push notifications.

## Local demo secrets

Run `./start-paylink.ps1` on Windows PowerShell. The script generates a machine-local `.env` containing:
- SQL Server password
- Admin API key
- TopUpNet mock callback secret
- ElectroCo mock HMAC signing secret
- A unique Compose project and SQL data volume name

`.env` is ignored by Git. Do not commit it or send it in chat. Each developer gets their own local secrets and database volume. The demo does not require real provider tokens.

## Real integration credentials

If real provider integrations are added later, store credentials in GitHub Actions Secrets or a dedicated secret manager. Never place them in source code, Docker images, `.env.example`, issue comments, or committed workflow files.

## Limitations

The customer registration flow is a demo flow without authentication. Admin/support endpoints are protected by the configured API key, but this is not a complete production identity/access-management solution. Do not expose this demo to the public internet or use real customer/payment data.
