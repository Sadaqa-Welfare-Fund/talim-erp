## 1. Bound the shared value objects

Files under `backend/Shared/Talim.Erp.SharedKernel/ValueObjects/`.

- [x] 1.1 `EmailAddress.cs` — `public const int MaxLength = 256;`, documented the way
      `ProjectActivityLog.MaxDescriptionLength` documents its own bound
- [x] 1.2 `EmailAddress.TryCreate` — reject a trimmed value longer than `MaxLength`, returning `false`
      on the same terms as a format mismatch so every existing caller handles it unchanged
- [x] 1.3 `PhoneNumber.cs` — `public const int MaxLength = 64;` and the same check in `TryCreate`
- [x] 1.4 Confirm `Create` inherits the rejection through `TryCreate` rather than repeating the check,
      so the throwing and non-throwing paths cannot disagree

## 2. Bound the plain-string columns

- [x] 2.1 `Shared/Talim.Erp.SharedKernel/ValueObjects/Address.cs` — the address fields are a value
      object, not loose properties on `Partner`, so their bounds belong here beside `EmailAddress` and
      `PhoneNumber`: `MaxLineLength` 200 (Line1 and Line2 share a column width and a reason),
      `MaxCityLength` / `MaxStateLength` 120, `MaxPostalCodeLength` 30
- [x] 2.2 `Address.Create` currently guards only `NullOrWhiteSpace` on line 1 and city — add the length
      checks so it obeys the same rule as the other two value objects. Note it throws rather than
      offering a `TryCreate`; keep that shape rather than inventing a second idiom in this change
- [x] 2.3 `Domain/Partners/Aggregates/Partner.cs` — `Website` is a plain property with no value object,
      so its bound (300) goes on the aggregate, following `align-catalogue-name-lengths`

## 3. Point the mappings at the declarations

- [x] 3.1 `ContactConfiguration.cs` — `Email`, `Phone`, `Whatsapp`, `EmergencyContact` read
      `EmailAddress.MaxLength` / `PhoneNumber.MaxLength`
- [x] 3.2 `PartnerConfiguration.cs` — `Email`, `Phone` likewise
- [x] 3.3 `PartnerConfiguration.cs` — `Website` and the five address properties read the constants from
      task 2
- [x] 3.4 Grep both configurations for a remaining numeric `HasMaxLength` on a bounded field; a
      half-applied sweep must be visible rather than plausible

## 4. Close the write surfaces

Twenty-four rules across four validators. Each references a constant, never a literal.

- [x] 4.1 `CreateContactCommandValidator` — `MaximumLength` on `Email`, `Phone`, `Whatsapp`,
      `EmergencyContact`
- [x] 4.2 `UpdateContactCommandValidator` — the same four
- [x] 4.3 `CreatePartnerCommandValidator` — `Email`, `Phone`, `Website`, `AddressLine1`,
      `AddressLine2`, `AddressCity`, `AddressState`, `AddressPostalCode`
- [x] 4.4 `UpdatePartnerCommandValidator` — the same eight
- [x] 4.5 Confirm each rule sits so that an over-length value reports a length error rather than the
      format message — order the length rule ahead of the `Must(TryCreate)` check if FluentValidation
      would otherwise report the format failure first

## 5. Remove the dead duplicate

- [x] 5.1 Delete `Shared/Talim.Erp.SharedKernel/Validation/ValidationExtensions.cs` after confirming
      `MustBeValidEmail` and `MustBeValidPhoneNumber` still have no call sites — re-run the search
      rather than trusting the earlier one
- [x] 5.2 Remove the now-empty `Validation` folder if nothing else lives in it

## 6. Verify

- [x] 6.1 Search Identity and Notifications for any construction of `EmailAddress`/`PhoneNumber` that
      would now be rejected; `SharedKernel` is shared and `TryCreate` is getting stricter
- [x] 6.2 `dotnet build` the backend solution — no new warnings
- [x] 6.3 Confirm no migration is needed: run the EF pending-model-changes check against the SRM
      context and expect no model diff
- [x] 6.4 Add boundary tests beside the existing validator tests in
      `tests/Talim.Erp.Srm.Application.UnitTests/`: for each of the twelve bounded fields, a value at
      the limit is accepted and one character over is rejected, asserted against both the create and
      the update validator
- [x] 6.5 Add value-object tests in `tests/Talim.Erp.SharedKernel.UnitTests/`: `TryCreate` returns
      `false` for a well-formed over-length email and phone, and `true` at exactly the maximum
- [x] 6.6 Verify the new tests fail without the change — revert one constant or one rule, watch it go
      red, restore. A boundary test never seen red does not prove the boundary exists
- [x] 6.7 `dotnet test` the SRM projects, `SharedKernel.UnitTests` and `Architecture.Tests`
- [x] 6.8 `openspec validate bound-contact-partner-string-lengths --strict`

## 7. Close the loop

- [ ] 7.1 Reply on the PR thread: confirm the finding, state that the gap covered twelve columns across
      four validators rather than one file, that Partner's address fields have no value object at all,
      that Campaign and Project were checked and are clean, and that the bound now lives on the value
      object so the mappers cannot bypass it
- [ ] 7.2 Raise the deferred items as their own changes: bounding the `jsonb` additional-contact lists,
      and the still-missing global exception handler that turns each of these mismatches into a 500
- [ ] 7.3 Run `/opsx:archive bound-contact-partner-string-lengths` once the PR thread is resolved
