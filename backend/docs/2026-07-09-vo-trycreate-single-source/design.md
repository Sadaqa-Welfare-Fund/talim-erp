## Context

`EmailAddress` and `PhoneNumber` (SharedKernel) each hold a private compiled regex and a `Create` factory that throws `ArgumentException` on a format mismatch. `CreatePartnerCommandValidator` copies both regexes (`[GeneratedRegex] EmailRegex()` / `PhoneRegex()`) to validate format up front for a clean 400. So each format rule lives in two places and can drift. (The handler's former third copy — `TryBuild(() => EmailAddress.Create(...))` — was already removed when validation moved to the validator.)

The reference repo gives no precedent: its `EmailAddress`/`PhoneNumber` VOs are identical in shape and are not used by any Assets command/validator, so it never had a partner/contact email in the write path. This is a sadaqa-specific case; DRY decides it.

## Goals / Non-Goals

**Goals:**
- One source of truth for each VO's format: the VO itself.
- Validator validates format by calling the VO, not by copying its regex.
- No behavior or contract change.

**Non-Goals:**
- Changing the handler (it keeps calling `Create`).
- Deduplicating the address/bank-account `NotEmpty` mirrors of `Guard.Against.NullOrWhiteSpace` (trivial, no regex, low drift).
- Adding `TryCreate` to `Address`/`BankAccount` (multi-field; not worth it now).

## Decisions

- **Expose `TryCreate` on the VO** (`EmailAddress`, `PhoneNumber`), the .NET `TryParse` idiom, consistent with the `SmartEnum.TryFromName` the validator already uses. Signature: `static bool TryCreate(string? value, out TVo? result)` — `false` for null/blank or bad format, `true` with the constructed VO otherwise. *Alternative rejected:* `Must(() => Create(...) )` with a try/catch — throw-for-control-flow, allocates and throws per validation.
- **`Create` delegates to `TryCreate`.** `Create` keeps its `Guard.Against.NullOrWhiteSpace` (preserving the null/blank message) then calls `TryCreate`, throwing `ArgumentException` on `false`. The regex is referenced only inside `TryCreate`. Behavior/messages unchanged.
- **Validator calls `TryCreate`.** Replace `Must(email => EmailRegex().IsMatch(email))` with `Must(email => EmailAddress.TryCreate(email, out _))` (same for phone). Delete the `[GeneratedRegex]` members; the class no longer needs `partial` and drops the `System.Text.RegularExpressions` using.
- **Scope to email + phone.** These are the regex-backed VOs where drift matters. Address/bank-account required-field checks stay as validator `NotEmpty` (they mirror simple guards, no regex).

## Risks / Trade-offs

- SharedKernel API grows by two static methods → additive, no behavior change, reusable by all modules (Contact will call the same `TryCreate`).
- `TryCreate` must exactly reproduce `Create`'s accept/reject set → guaranteed by making `Create` delegate to `TryCreate` (one code path), so they cannot diverge.
- Trimming: `Create` trims before constructing; `TryCreate` does the same so the stored value matches today's behavior.

## Migration Plan

1. Add `TryCreate` to `EmailAddress` and `PhoneNumber`; refactor `Create` to delegate to it (regex referenced only in `TryCreate`).
2. Update `CreatePartnerCommandValidator` to call `TryCreate`; remove the `[GeneratedRegex]` members, `partial`, and the regex using.
3. Add VO unit tests for `TryCreate` (valid, invalid format, null/blank); keep the existing validator tests green.
4. Build clean + Partner test suite green.
5. Rollback: restore the validator regexes and revert the VO `Create` bodies — local; `TryCreate` can stay harmlessly or be removed.

## Open Questions

- Whether to also add `TryCreate` to `Address`/`BankAccount` — deferred; their validator rules are simple `NotEmpty` mirrors, not regex, so drift risk is negligible.
