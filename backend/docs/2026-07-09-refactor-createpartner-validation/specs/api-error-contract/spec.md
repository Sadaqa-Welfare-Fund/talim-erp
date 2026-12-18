## ADDED Requirements

### Requirement: Stateless validation lives in the validator

The system SHALL perform stateless input validation — format, catalogue/enum membership, and required-when-present rules — in the FluentValidation validator, so each such rule has a single home and is not duplicated in the handler. The handler SHALL perform only resolution (turning validated primitives into value objects / SmartEnums), stateful checks that need I/O (e.g. DB existence of a referenced id), and aggregate construction. `DomainExceptionBehavior` remains the safety net that maps any value-object/enum exception to the same `Result.Invalid`.

#### Scenario: Catalogue membership checked in the validator

- **WHEN** a create/update command carries a catalogue value (e.g. `partnerType`, `country`, `riskLevel`, a program area, a red flag)
- **THEN** the validator rejects an out-of-catalogue value via a `SmartEnum.TryFromName` rule, and the handler does not re-accumulate that error

#### Scenario: No duplicated stateless rule

- **WHEN** a stateless rule (e.g. email format, address-required-when-present) exists
- **THEN** it is declared once in the validator and not repeated in the handler

#### Scenario: Stateful checks stay in the handler

- **WHEN** a check needs I/O (e.g. verifying a referenced entity exists)
- **THEN** it stays in the handler and returns `Result.Invalid`, not in the validator
