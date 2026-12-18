## Why

The email and phone format rules exist twice: once in the `EmailAddress` / `PhoneNumber` value objects (their regex) and again as a copied regex in `CreatePartnerCommandValidator`. Two copies drift. This makes the value object the single source of truth by exposing a `TryCreate` on it (the .NET `TryParse` idiom, consistent with the `SmartEnum.TryFromName` this validator already uses), having the validator call it, and dropping the validator's regexes.

## What Changes

- Add `static bool TryCreate(string? value, out EmailAddress? result)` to `EmailAddress` and `static bool TryCreate(string? value, out PhoneNumber? result)` to `PhoneNumber` (SharedKernel). Each returns `false` for null/blank or format mismatch, `true` with the constructed VO otherwise.
- `Create` delegates to `TryCreate` (throws on `false`) so the format regex lives in exactly one place per VO. Existing `Create` behavior/messages are preserved.
- `CreatePartnerCommandValidator`: replace the email/phone `Must(regex)` rules with `Must(x => EmailAddress.TryCreate(x, out _))` / `PhoneNumber.TryCreate`, and delete the `[GeneratedRegex]` `EmailRegex()`/`PhoneRegex()` members (the class no longer needs `partial`).
- The handler is unchanged (still calls `Create`, trusting the validator).

Not breaking: same validation outcome and 400 behavior. Additive VO API; internal refactor of the validator.

## Capabilities

### Modified Capabilities
- `api-error-contract`: refine the "stateless validation lives in the validator" convention — format validation SHALL delegate to the value object's `TryCreate` (single source of truth), not duplicate the VO's regex in the validator.

## Impact

- **SharedKernel**: `EmailAddress`, `PhoneNumber` gain `TryCreate`; `Create` delegates to it. Additive; reusable by every module's validators (Contact will need it).
- **Module `Talim.Erp.Srm`**: `CreatePartnerCommandValidator` calls `TryCreate` and drops the two regexes.
- **Tests**: add `TryCreate` cases to the VO unit tests (valid / invalid / null); existing validator tests stay green.
- **Follow-up (out of scope)**: the address/bank-account `NotEmpty` mirrors of `Guard.Against.NullOrWhiteSpace` are trivial and left as-is; a future `Contact` validator reuses `TryCreate`.
