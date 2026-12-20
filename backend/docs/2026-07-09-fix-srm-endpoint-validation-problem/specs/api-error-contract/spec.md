## ADDED Requirements

### Requirement: Validation failures return a per-field ValidationProblem

The system SHALL map an `Invalid` result from an SRM endpoint to an RFC7807 `ValidationProblem` (`400`) carrying a per-field `errors` dictionary, keyed by the field identifier, rather than collapsing the field errors into a single `detail` string. Endpoints SHALL use `result.ToValidationProblem()` and SHALL declare `ValidationProblem` in their typed `Results<...>` union.

#### Scenario: Multiple invalid fields

- **WHEN** a request fails validation on more than one field (e.g. an invalid `partnerType` and an invalid `email`)
- **THEN** the response is `400` with an `errors` dictionary containing one entry per field, each listing its message(s)

#### Scenario: Typed union declares the shape

- **WHEN** an endpoint can return a validation failure
- **THEN** its `Results<...>` union includes `ValidationProblem`, so the 400 shape is part of the documented contract

### Requirement: Endpoints keep the typed results union

The system SHALL keep SRM endpoints returning a FastEndpoints typed `Results<...>` union and mapping `ResultStatus` per endpoint, rather than writing to `HttpContext` via the centralized `ExecuteFailureAsync` helper. This preserves OpenAPI response documentation derived from the signature and compile-time result-shape checking.

#### Scenario: Non-validation failures still map to ProblemDetails

- **WHEN** an SRM endpoint returns a non-validation failure (e.g. `NotFound`)
- **THEN** it maps to the conventional RFC7807 ProblemDetails status via the typed union (e.g. `ToProblem(...)`), without using `ExecuteFailureAsync`
