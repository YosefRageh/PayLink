# 🏗️ PayLink - System Architecture
# PayLink - System Architecture

## 1. Architectural Style

PayLink follows a **Layered Monolithic Architecture**.

The application is organized into separate layers, each responsible for a specific part of the system. The backend is deployed as a single ASP.NET Core Web API application, while SQL Server runs as a separate database service.

### Why This Architecture?

This architecture was selected because:

- It separates responsibilities between presentation, application logic, domain logic, and infrastructure.
- It improves maintainability and testability.
- It provides a clear structure for implementing payment and wallet operations.
- It supports integration with multiple external billers.
- It avoids the additional complexity of distributed microservices for the current project scope.

## 2. Technology Stack

| Component | Technology |
|---|---|
| Programming Language | C# |
| Framework | .NET 10 |
| Backend API | ASP.NET Core Web API |
| Database | Microsoft SQL Server 2022 |
| Containerization | Docker and Docker Compose |
| Testing Framework | xUnit |
| CI | GitHub Actions |

## 3. Solution Structure

The current solution contains five projects:

```text
PayLink
│
├── src
│   ├── PayLink.API
│   ├── PayLink.Application
│   ├── PayLink.Domain
│   └── PayLink.Infrastructure
│
└── tests
    └── PayLink.Tests
```

### 3.1 API Layer - PayLink.API

Responsible for:
- Exposing HTTP endpoints through ASP.NET Core Web API.
- Receiving and processing incoming HTTP requests.
- Returning appropriate HTTP responses.
- Delegating application operations to the Application layer.
- Configuring application startup and dependency injection.

### 3.2 Application Layer - PayLink.Application

Responsible for:
- Implementing application use cases.
- Coordinating business operations.
- Managing application workflows.
- Connecting the API layer with domain operations.

### 3.3 Domain Layer - PayLink.Domain

Responsible for:
- Representing the core business concepts.
- Defining domain entities and business rules.
- Maintaining important business constraints.
- Representing payment and wallet-related behavior.

The Domain layer does not depend on the API or Infrastructure projects.

### 3.4 Infrastructure Layer - PayLink.Infrastructure

Responsible for:
- Providing infrastructure-related implementations.
- Handling database access and persistence.
- Supporting communication with external systems.
- Providing technical services required by the application.

### 3.5 Tests Layer - PayLink.Tests

Responsible for:
- Containing automated tests.
- Verifying domain behavior and business rules.
- Testing important financial and payment scenarios.

## 4. Project Dependencies

The current project references are organized as follows:

| Project | References |
|---|---|
| PayLink.API | PayLink.Application, PayLink.Infrastructure |
| PayLink.Application | PayLink.Domain |
| PayLink.Domain | None |
| PayLink.Infrastructure | PayLink.Domain |
| PayLink.Tests | PayLink.Domain |

The Domain project is independent of the other implementation projects.

The API project acts as the application entry point and references the Application and Infrastructure projects.

## 5. Modular Organization

Although the current implementation uses separate technical layers, the PayLink business functionality can be organized into logical modules within the monolithic application.

These modules represent business responsibilities and do not necessarily correspond to separate .NET projects.

### 5.1 Account Management Module

Responsible for:
- Customer and agent account management.
- Verification levels.
- Account blocking and unblocking.
- Daily transaction limits.

### 5.2 Wallet and Ledger Module

Responsible for:
- Wallet operations.
- Available and held balances.
- Recording financial movements.
- Maintaining an append-only ledger.
- Preventing negative balances.

### 5.3 Biller Catalog Module

Responsible for:
- Managing billers and services.
- Providing available services to customers.
- Defining required bill inquiry fields.
- Defining service payment limits.

### 5.4 Payment Processing Module

Responsible for:
- Validating payment requests.
- Checking idempotency and transaction limits.
- Coordinating wallet holds.
- Submitting payment requests to billers.
- Managing payment states and recovery operations.

### 5.5 Biller Integration Module

Responsible for:
- Integrating with external billers.
- Handling different communication protocols.
- Processing biller responses and callbacks.
- Isolating provider-specific integration logic.

### 5.6 Fees and Commissions Module

Responsible for:
- Calculating service fees.
- Applying fixed, percentage-based, tiered, and promotional fee rules.
- Calculating agent commissions.

### 5.7 Notifications Module

Responsible for:
- Sending SMS and push notifications.
- Retrying failed notification attempts.
- Tracking notification delivery status.

### 5.8 Reconciliation Module

Responsible for:
- Comparing internal transactions with biller settlement records.
- Identifying financial differences.
- Supporting daily reconciliation.

### 5.9 Audit Module

Responsible for:
- Recording financial operations.
- Recording administrative and support actions.
- Maintaining actor, timestamp, and reason information.

## 6. Module Communication

Business operations are coordinated through the application layer.

The Payment Processing module coordinates the payment lifecycle and interacts with the relevant business responsibilities, including wallet operations, fee calculation, biller integration, and notifications.

Modules should communicate through clearly defined responsibilities and interfaces to avoid unnecessary coupling.

The logical modules are part of the same application and are not independently deployed services.

## 7. Database Interaction

PayLink uses Microsoft SQL Server 2022 as its relational database.

Database access is handled through the Infrastructure layer.

The following financial principles must be maintained:

- Every financial movement must be recorded in an append-only ledger.
- Wallet balances must be derived from ledger records.
- Monetary calculations must use exact decimal values.
- Financial operations must maintain consistency.
- Idempotency and concurrency protection must prevent duplicate charges and negative balances.

## 8. External Biller Integration

PayLink integrates with multiple external billers through the Biller Integration responsibility.

Each biller may use a different communication protocol.

The requirements specify:

| Biller | Integration Protocol |
|---|---|
| ElectroCo | REST/JSON |
| AquaCo | SOAP-style XML over HTTP |
| TopUpNet | Asynchronous REST/JSON |
| NetCo | Biller-specific integration |

Biller-specific integration logic should be isolated from the main payment processing workflow.

This allows new billers to be added with minimal changes to the core payment functionality.

## 9. Deployment Architecture

The application is deployed using Docker Compose.

The Docker Compose deployment contains two services:

- **paylink-api:** Builds the ASP.NET Core Web API and serves the static frontend from the same origin.
- **sqlserver:** Runs Microsoft SQL Server 2022 and stores persistent database data using a Docker volume.

The API service depends on the SQL Server service health check before starting.

The backend is deployed as one application rather than multiple independently deployed business services.

## 10. Architectural Decisions

| ID | Decision | Reason |
|---|---|---|
| DEC-01 | Layered Architecture | Separates technical responsibilities. |
| DEC-02 | Monolithic Deployment | Keeps the application simple for the current project scope. |
| DEC-03 | Append-only Ledger | Maintains a reliable financial history. |
| DEC-04 | Ledger-derived Balances | Keeps the ledger as the source of financial truth. |
| DEC-05 | Biller Integration Abstraction | Isolates external provider differences. |
| DEC-06 | Idempotent Payment Processing | Prevents duplicate financial operations. |
| DEC-07 | Unknown Payment State | Prevents premature fund release when a biller response is uncertain. |
| DEC-08 | Decimal Monetary Values | Avoids floating-point precision errors. |

### Alternatives Considered

**Hexagonal Architecture:**

This architecture provides strong isolation between the domain and external systems. However, the team uses a layered project structure in the current implementation.

**Microservices Architecture:**

Microservices allow independent deployment and scaling, but introduce additional distributed-system complexity. A monolithic deployment is more suitable for the current project scope.

## 11. Design Diagrams

The following diagrams document the system design:

1. Use Case Diagrams.
2. Domain Class Diagram.
3. Pay Bill Sequence Diagram.
4. Payment State Diagram.
5. Refund Sequence Diagram.
6. Database ER Diagram.

## 12. Implemented Physical Database Model

The current EF Core model has eleven physical tables:

1. `Users`
2. `Wallets`
3. `Payments`
4. `LedgerEntries`
5. `PaymentRetrySchedules`
6. `OutboxMessages`
7. `BillerServices`
8. `AuditLogs`
9. `PaymentStatusHistories`
10. `RefundRequests`
11. `PlatformSettings`

The ER diagram at `docs/design/database-er.puml` reflects this physical model.
Wallet balances are calculated from ledger rows; no mutable balance columns are
stored. `Wallets.BalanceVersion` is a concurrency token incremented with each
ledger mutation, so a stale concurrent write is rejected by EF Core. Each ledger
wallet/payment/type combination is unique. Missing initial biller services and
default platform settings are inserted after migrations. Refund approval appends
a `Refund` ledger row rather than editing a previous financial entry. Fee, limit,
promotion, and commission settings are persisted in `PlatformSettings` and can be
updated through admin endpoints without rebuilding the application.

## 13. Consistency Review

The design must be reviewed to ensure:

- All diagrams match the functional requirements.
- Payment flows follow the defined business rules.
- Payment state transitions are valid.
- Database entities and relationships support the domain model.
- Financial operations preserve ledger consistency and idempotency.
- The diagrams remain consistent with the layered architecture and deployment structure.
