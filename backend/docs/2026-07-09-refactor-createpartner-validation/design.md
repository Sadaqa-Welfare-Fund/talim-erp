## Context

`CreatePartnerCommandHandler` accumulates `ValidationError`s while parsing SmartEnums and building value objects, returning `Result.Invalid`. `CreatePartnerCommandValidator` (run by `ValidationBehavior`) also validates Name, Email format, and address-required-when-present, signalling failure by throwing `ValidationException`.

Key project fact the review did not account for: the pipeline order is `Logging → DomainException → … → Validation → Transaction`, and `DomainExceptionBehavior` (outer) **catches the `ValidationException`** thrown by `ValidationBehavior` and maps it — via `DomainExceptionResultMapper` — to the same `Result<T>.Invalid(per-field)` the handler returns. The endpoint then renders both through `ToValidationProblem()`. So the two failure paths already converge on one 400 contract.

The real defects are therefore not "two contracts" but:
- **Duplication**: Email and address are validated in both the validator and the handler.
- **Split cohesion**: stateless enum/catalogue checks live only in the handler, away from the other input rules.

Reference repo (`../sadaqa_erp`) principle (not absolute truth, but consistent with this project): stateless checks (`NotEmpty`, ranges, format) live in the validator; stateful checks that need I/O (e.g. `IsCategoryActiveAsync`) live in the handler as `Result.Invalid`. sadaqa's enum membership is stateless, so by that principle it belongs in the validator.

## Goals / Non-Goals

**Goals:**
- Single home per rule: all stateless validation (format, enum/catalogue membership, required-when-present) in the validator.
- Handler reduced to resolve (`FromName` / VO `Create`) + construct + persist + map.
- Remove the Email/address duplication.
- Preserve the existing 400 behavior and per-field shape.

**Non-Goals:**
- Changing the 400 contract or the endpoint mapping (already unified).
- Moving stateful checks (there are none in CreatePartner today; a future `partnerId`-exists check would stay in the handler).
- Refactoring other command handlers (follow-up).

## Decisions

- **Enum membership → validator via `Must`.** For each catalogue field, `RuleFor`/`RuleForEach` with `.Must(n => SmartEnum<TEnum>.TryFromName(n, ignoreCase: true, out _))`. A small private helper keeps the rules terse. *Alternative rejected:* keep it in the handler — that is the current split; moving it unifies with the other input rules and matches sadaqa's stateless→validator principle.
- **Handler resolves, does not re-validate.** After the validator guarantees membership/format, the handler calls `SmartEnum<TEnum>.FromName(...)` and the VO `Create(...)` to get the objects, with no `TryBuild`/error accumulation. If anything still throws, `DomainExceptionBehavior` maps it to `Result.Invalid` — the safety net stays. *Trade-off:* enum names are read twice (validate in validator, resolve in handler) — a negligible dictionary lookup, accepted for the single-home win.
- **Remove the duplicated Email/address checks from the handler** (the validator already owns them); add phone-format and bank-account-format rules to the validator so those are covered there too.
- **Contract unchanged.** Same per-field `ValidationProblem` at the endpoint; `DomainExceptionBehavior` already made the paths converge.

## Risks / Trade-offs

- Validator/handler could drift (validator allows a name the handler can't resolve) → low risk: same SmartEnum source; and `DomainExceptionBehavior` catches a stray `FromName` throw as `Result.Invalid`.
- `RuleForEach(...).Must(...)` per-item messages are a bit verbose in the validator → accepted; a shared helper keeps it readable.
- Double read of enum names (validate + resolve) → negligible.

## Migration Plan

1. Add enum-membership `Must` rules (single + list) + phone-format + bank-account-format rules to `CreatePartnerCommandValidator`.
2. Strip `ParseOne`/`ParseList`/`TryBuild`/error-accumulation from `CreatePartnerCommandHandler`; resolve via `FromName`/VO `Create`, construct, persist, map.
3. Keep the invalid-input handler tests green (now failing via the validator path); add validator tests for enum membership.
4. Build clean + Partner test suite green.
5. Rollback: restore the handler's parse/try-build block and remove the added validator rules — local, no contract change.

## Open Questions

- Whether to extract the SmartEnum `Must` helper into a shared validation utility for reuse by future validators — defer until a second command needs it.
