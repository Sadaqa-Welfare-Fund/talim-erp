## MODIFIED Requirements

### Requirement: Stateless validation lives in the validator

The system SHALL perform stateless input validation — format, catalogue/enum membership, and required-when-present rules — in the FluentValidation validator, so each such rule has a single home and is not duplicated in the handler. Format validation that a value object already enforces SHALL delegate to that value object's `TryCreate` (single source of truth), rather than re-declaring the value object's regex in the validator. The handler SHALL perform only resolution (turning validated primitives into value objects / SmartEnums), stateful checks that need I/O (e.g. DB existence of a referenced id), and aggregate construction. `DomainExceptionBehavior` remains the safety net that maps any value-object/enum exception to the same `Result.Invalid`.

#### Scenario: Catalogue membership checked in the validator

- **WHEN** a create/update command carries a catalogue value (e.g. `partnerType`, `country`, `riskLevel`, a program area, a red flag)
- **THEN** the validator rejects an out-of-catalogue value via a `SmartEnum.TryFromName` rule, and the handler does not re-accumulate that error

#### Scenario: Format validation delegates to the value object

- **WHEN** a field has a value object that enforces its format (e.g. email, phone)
- **THEN** the validator validates it by calling the value object's `TryCreate`, and does not keep a copy of the value object's regex

#### Scenario: No duplicated stateless rule

- **WHEN** a stateless rule (e.g. email format, address-required-when-present) exists
- **THEN** it is declared once — in the validator or, for a value-object format, in the value object it delegates to — and not repeated in the handler

#### Scenario: Stateful checks stay in the handler

- **WHEN** a check needs I/O (e.g. verifying a referenced entity exists)
- **THEN** it stays in the handler and returns `Result.Invalid`, not in the validator
