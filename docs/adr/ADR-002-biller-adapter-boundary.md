# ADR-002: Isolate biller protocols behind adapters

- **Status:** Accepted
- **Date:** 2026-12-18
- **Decision owners:** PayLink team

## Context

ElectroCo uses a REST/JSON mock, AquaCo uses SOAP-style XML, and TopUpNet uses an
asynchronous callback. Putting protocol details in the payment use case would
couple payment processing to every provider's data format and response behavior.

## Options considered

1. **Provider branches in `PaymentProcessingService`:** fewer files initially,
   but the core payment workflow would grow provider-specific conditions and
   regressions would affect unrelated providers.
2. **One adapter per provider behind `IBillerGateway`:** each adapter translates
   the provider request/response into `BillerResult`; the payment workflow sees
   one stable contract.
3. **Separate microservice per biller:** strong deployment isolation, but adds
   network calls, service discovery, operational overhead, and distributed
   failure modes not justified for the current coursework scope.

## Decision

Use `IBillerGateway` and `BillerGatewayResolver`. `ElectroCoRestGateway`,
`AquaCoSoapGateway`, `TopUpNetAsyncGateway`, and `NetCoGateway` own protocol
translation. `PaymentProcessingService` coordinates the common lifecycle.

## Consequences

- Provider formats stay outside the Domain layer and payment workflow.
- Adding a new provider requires a new adapter and a resolver/DI registration;
  the current implementation does not load arbitrary gateway code from the
  database catalog alone.
- ElectroCo API v2 changes are localized in the ElectroCo adapter, including
  piaster conversion and HMAC-SHA256 signing in the local mock.
