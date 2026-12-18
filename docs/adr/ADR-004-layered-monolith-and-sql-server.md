# ADR-004: Deploy a layered monolith with SQL Server

- **Status:** Accepted
- **Date:** 2026-12-18
- **Decision owners:** PayLink team

## Context

The coursework needs a runnable, understandable system with clear separation
between API, application workflows, domain rules, persistence, and provider
adapters. The team must demonstrate Docker, database migrations, and operational
health checks without incurring unnecessary distributed deployment complexity.

## Options considered

1. **Layered monolith + SQL Server:** single deployable API with explicit project
   boundaries and one relational database.
2. **Hexagonal monolith + SQL Server:** stronger port/adapter emphasis and
   similar runtime simplicity, but would require reorganizing the current
   project structure and dependency direction.
3. **Microservices + message broker + distributed databases:** independent
   scaling and deployment, but more infrastructure, eventual consistency,
   observability, and local orchestration complexity.

## Decision

Retain the layered monolith: `PayLink.API`, `PayLink.Application`,
`PayLink.Domain`, and `PayLink.Infrastructure`, deployed with SQL Server in
Docker Compose. Use the outbox for decoupled notification dispatch within the
monolith. Treat extraction into independent services as a future production
step, not a claimed current capability.

## Consequences

- Local setup and demonstration remain simple.
- Domain and application tests can run without an external biller.
- API, payment processing, and NetCo reconciliation still share one deployment.
- Notifications have an outbox-driven worker; reconciliation remains synchronous.
