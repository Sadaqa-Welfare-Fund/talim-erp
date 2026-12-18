## ADDED Requirements

### Requirement: Feature-local mapper

The system SHALL place each feature's mapping in a feature-local `internal static` mapper class under `Application/Features/<Feature>/Mappers`, mirroring the reference repo layout. A single feature mapper SHALL perform both read transforms — domain aggregate → DTO and DTO → API-contract response — and DTOs SHALL remain module-level under `Application/DTOs`.

#### Scenario: Mapper lives with its feature

- **WHEN** mapping is defined for a feature (e.g. Partners)
- **THEN** it is an `internal static` class at `Application/Features/<Feature>/Mappers` that exposes the domain→DTO and DTO→response methods, and there is no separate module-level or Api-layer mapper for that feature

#### Scenario: Handler and endpoint use the feature mapper

- **WHEN** a query/command handler produces a DTO, or an endpoint produces a response
- **THEN** the handler calls the feature mapper's domain→DTO method and the endpoint calls its DTO→response method

### Requirement: Conversions inside the mapper

The system SHALL keep the value-object and SmartEnum conversions a feature mapper needs as static methods inside that mapper class. A value object SHALL project via its `.Value` and a SmartEnum via its `.Name`; nested value objects (e.g. `Address`, `BankAccount`) SHALL be converted by static helpers in the same class.

#### Scenario: Value object and SmartEnum flatten inside the mapper

- **WHEN** the domain→DTO transform encounters a value object or SmartEnum (single or in a collection)
- **THEN** a static conversion method inside the feature mapper yields its `.Value` / `.Name`, without a shared external converter

### Requirement: Request-to-command mapping in the endpoint

The system SHALL construct the command from the API request inline in the endpoint, following the reference-repo convention, rather than in a mapper class.

#### Scenario: Endpoint builds the command

- **WHEN** an endpoint receives an API request that maps to a command
- **THEN** the endpoint constructs the command inline and dispatches it, with no request→command mapper class
