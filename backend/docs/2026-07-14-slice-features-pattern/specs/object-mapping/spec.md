## MODIFIED Requirements

### Requirement: Feature-local mapper

The system SHALL place each feature's mapping in a feature-local `internal static` mapper class under `Application/Features/<Feature>/Mappers`, mirroring the reference repo layout. A single feature mapper SHALL perform both the read transforms — domain aggregate → DTO and DTO → API-contract response — and the write-side transform that builds the aggregate's domain construction input (parameter object) from its command. DTOs SHALL remain module-level under `Application/DTOs`.

#### Scenario: Mapper lives with its feature

- **WHEN** mapping is defined for a feature (e.g. Partners)
- **THEN** it is an `internal static` class at `Application/Features/<Feature>/Mappers` that exposes the domain→DTO, DTO→response, and command→construction-input methods, and there is no separate module-level or Api-layer mapper for that feature

#### Scenario: Handler and endpoint use the feature mapper

- **WHEN** a query/command handler produces a DTO, or an endpoint produces a response
- **THEN** the handler calls the feature mapper's domain→DTO method and the endpoint calls its DTO→response method

## ADDED Requirements

### Requirement: Command-to-construction-input mapping in the mapper

The system SHALL build an aggregate's domain construction input (parameter object, e.g. `PartnerProfile`) from its command inside the feature mapper, so command handlers stay thin and multiple write flows (e.g. create and update) reuse one mapping. This transform SHALL own the SmartEnum `FromName` resolution and value-object construction it needs as static helpers in the mapper class, mirroring the read side's flatten helpers. Any invalid value surfaced by a value-object or SmartEnum factory is left to propagate as a domain exception mapped to a validation result by the pipeline.

#### Scenario: Handler delegates construction input to the mapper

- **WHEN** a create/update command handler needs the aggregate's construction input
- **THEN** it calls the feature mapper's command→construction-input method rather than assembling the parameter object inline, and passes the result to the aggregate factory

#### Scenario: Write-side resolution lives in the mapper

- **WHEN** the command→construction-input transform encounters a SmartEnum code or a value-object primitive (single or in a collection)
- **THEN** a static helper inside the feature mapper resolves it via the SmartEnum `FromName` / value-object `Create` factory, without a shared external converter
