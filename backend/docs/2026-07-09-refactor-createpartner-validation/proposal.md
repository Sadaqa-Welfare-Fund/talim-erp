## Why

`CreatePartnerCommandHandler` re-validates input that is stateless: it parses SmartEnums, builds value objects, and accumulates `ValidationError`s into a `Result.Invalid`. Email and address are validated **twice** — once in `CreatePartnerCommandValidator` and again in the handler — and the enum/catalogue checks live only in the handler, split from the other input rules. This consolidates all stateless input validation in the validator (matching the reference repo's principle: stateless → validator, stateful/DB → handler), removing the duplication and shrinking the handler to resolution + aggregate construction.

Note: the two failure paths already produce an identical `400` contract in this project — `DomainExceptionBehavior` catches the validator's `ValidationException` and maps it to the same `Result.Invalid` the handler returns. So this is a duplication/cohesion cleanup, not a contract fix.

## What Changes

- Move the stateless catalogue/enum membership checks (`PartnerType`, `RiskLevel`, `Countries`, `Languages`, `ProgramAreas`, `RecommendedFor`, `CautionFor`, `AvoidFor`, `RedFlags`) into `CreatePartnerCommandValidator` as `Must(...)` rules using `SmartEnum.TryFromName`.
- Move phone-format and bank-account-format checks into the validator; keep the existing Name / Email / address-required rules there (remove their duplicate from the handler).
- Reduce `CreatePartnerCommandHandler` to: resolve enums via `FromName`, build value objects, construct the aggregate, persist, map to DTO. Remove `ParseOne`/`ParseList`/`TryBuild` and the error-accumulation block.
- Keep `DomainExceptionBehavior` as the safety net: if a VO/enum still throws, it is mapped to the same `Result.Invalid`.

Not breaking: the `400` contract and behavior are unchanged (same per-field `ValidationProblem`). This is an internal refactor.

## Capabilities

### Modified Capabilities
- `api-error-contract`: add the convention that stateless input validation (format, catalogue/enum membership, required-when-present) lives in the FluentValidation validator, while the handler performs resolution and stateful checks (e.g. DB existence) — so a given rule has a single home.

## Impact

- **Module `Talim.Erp.Srm`**: `CreatePartnerCommandValidator` gains the enum/phone/bank rules; `CreatePartnerCommandHandler` loses the parse/try-build/error-accumulation helpers.
- **No new dependencies**; no API contract change.
- **Tests**: existing `CreatePartnerCommandHandlerTests` invalid-input cases still return `Invalid` (now via the validator path); add/adjust validator tests for the enum membership rules.
- **Follow-up (out of scope)**: apply the same validator/handler split to future command handlers (Contact, Project).
