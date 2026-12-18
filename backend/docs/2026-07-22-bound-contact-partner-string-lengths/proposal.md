## Why

`EmailAddress` and `PhoneNumber` validate format and nothing else. Their regexes are unbounded by
construction — `^[^@\s]+@[^@\s]+\.[^@\s]+$` and a `PhoneNumber` whose trailing `[-\s\./0-9]*`
accepts any length — so a regex-valid value of arbitrary size passes validation, passes the value
object, and reaches `varchar(256)`/`varchar(64)`, where Postgres answers `22001
string_data_right_truncation`. The service registers no exception handler, so the caller gets an
unhandled 500 for a client-side input error. This is the same failure shape as the catalogue name
mismatch already fixed in `align-catalogue-name-lengths`, reached through a different door.

Measuring the surface rather than the one file raised in review: twelve capped columns across Contact
and Partner have no matching validator rule, over four validators. The Partner address fields go
through an `Address` value object that guards only against null or whitespace, so it has the same hole
for the same reason. Campaign and Project were checked and are clean.

A validator-only fix would close the HTTP path while leaving `EmailAddress.Create` able to return a
value object holding a value the system can never store — and the mappers call it directly
(`ContactMappers.cs:121`, `PartnerMappers.cs:89`). For these types length is part of validity, not a
storage detail.

## What Changes

- `EmailAddress` and `PhoneNumber` each declare a `public const int MaxLength` (256 and 64, the values
  every existing mapping already uses) and `TryCreate` refuses a longer value, so the value object can
  no longer be constructed around something unstorable.
- The six EF mappings that convert these value objects read those constants instead of repeating the
  number.
- `Address` — also a value object in `SharedKernel`, mapped through `OwnsOne` — declares bounds for its
  line, city, state and postal-code fields and enforces them in `Create`, which today guards only
  against null or whitespace. `Partner.Website` is a plain property with no type of its own, so its
  bound is a constant on the aggregate.
- All four validators — create and update, contact and partner — gain the missing `MaximumLength`
  rules, referencing the constants. Twenty-four rules: Contact `Email`/`Phone`/`Whatsapp`/
  `EmergencyContact`; Partner `Email`/`Phone`/`Website`/`AddressLine1`/`AddressLine2`/`AddressCity`/
  `AddressState`/`AddressPostalCode`.
- The explicit `MaximumLength` stays even though `TryCreate` now enforces the bound, so an over-length
  email reports a length error rather than `"Invalid email address format."`.
- Remove `SharedKernel/Validation/ValidationExtensions.cs`. `MustBeValidEmail` and
  `MustBeValidPhoneNumber` have no call sites anywhere in the repo and wrap `Create` in `try`/`catch`,
  which is the pattern the value objects' own doc comments tell validators not to use.
- Cover the boundaries: at the limit accepted, one over rejected, for each bounded field.

Deliberately excluded: bounding `AdditionalEmails`/`AdditionalPhones`, which serialise to `jsonb` and
so have no column to overflow. They accept unbounded input, but that is a payload-size concern rather
than this crash, and it needs its own decision about what the limit should be. Also excluded:
introducing a global exception handler, which is why any of this reaches the client as a 500 —
already tracked as a follow-up from `align-catalogue-name-lengths`.

## Capabilities

### New Capabilities

- `stored-value-bounds`: a value the system persists is bounded once, at the type or aggregate that
  owns it, and every write surface refuses what storage cannot hold. Covers the contactable value
  objects and the Contact/Partner string columns. The catalogue statement of the same rule already
  lives in `catalogues` and is not restated here.

### Modified Capabilities

None. `contact-aggregate`, `contact-api` and `contact-persistence` describe email and phone as
required fields but say nothing about their length, so no existing requirement text changes.

## Impact

- `Shared/Talim.Erp.SharedKernel/ValueObjects/EmailAddress.cs`, `PhoneNumber.cs` — constant plus a
  length check in `TryCreate`. **BREAKING for any caller that today constructs an over-length value
  object**: `Create` now throws and `TryCreate` returns `false` where both previously succeeded. No
  such caller exists in the repo — the only paths are the validators, the mappers and the EF
  conversions, all of which handle rejection already — but `SharedKernel` is shared with Identity and
  Notifications.
- `Shared/Talim.Erp.SharedKernel/Validation/ValidationExtensions.cs` — deleted.
- `Shared/Talim.Erp.SharedKernel/ValueObjects/Address.cs` — bounds for its fields, enforced in
  `Create`. Same shared-assembly caveat as the other two value objects.
- `Services/Talim.Erp.Srm/Domain/Partners/Aggregates/Partner.cs` — one constant, for `Website`.
- `Infrastructure/Persistence/Configurations/ContactConfiguration.cs`, `PartnerConfiguration.cs` —
  literals become constants.
- Four validators under `Application/Features/{Contacts,Partners}/Commands/` — 24 added rules.
- API behaviour: an over-length email, phone, website or address on contact or partner create/update
  changes from `500` to a `400` validation problem. Nothing that previously succeeded starts failing —
  the rejected values could never be stored.
- No migration: every constant equals the value its column already carries. To be verified, not
  assumed.
