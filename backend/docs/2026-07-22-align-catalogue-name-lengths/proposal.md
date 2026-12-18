## Why

`CreateCountriesCommandValidator` and `UpdateCountryCommandValidator` allow a 200-character country
name, but `CountryConfiguration` caps the column at 120 and the `Country` aggregate guards only
against null or whitespace. A name of 121–200 characters therefore passes validation, passes the
domain, and fails on `INSERT` with a Postgres `22001 string_data_right_truncation`. There is no
exception handler anywhere in the backend — `grep UseExceptionHandler|IExceptionHandler` returns
nothing — so the caller receives an unhandled 500 for what is a client-side input error.

Nothing links a validator's `MaximumLength` to its column's `HasMaxLength`. The two numbers are typed
independently in different layers, and the only reason seven of the eight catalogues still agree is
manual care. The repo already solved this for another aggregate family: `ProjectActivityLog`,
`ContactActivityLog`, `PartnerActivityLog` and `CampaignActivityLog` each own a
`public const int MaxDescriptionLength = 500` that their EF configuration reads. The catalogues never
adopted it.

The same PR review also surfaced that the country validator reports `"Campaign type name is
required."`, which is the visible end of a copy-paste trail that reached the Application command
contract and the domain doc comments.

## What Changes

- Each catalogue aggregate declares its own name length as a `public const int MaxNameLength`, and
  `ProgramArea` additionally declares `MaxDescriptionLength`. Values are the ones the columns already
  carry, so no column changes and no migration: CampaignType 200, Country 120, Currency 100,
  Language 120, PartnerType 120, ProgramArea 120 (description 1000), ProjectType 200, RedFlag 120.
- The eight EF configurations and the sixteen create/update validators read those constants instead
  of repeating a literal.
- **The only behaviour change:** the country validators drop from 200 to 120, which is the bug. A
  121–200 character country name now returns a validation error instead of a 500.
- Correct the copy-pasted text the review exposed: `"Campaign type name is required."` /
  `"Campaign type code is required."` on the country create validator, `"Campaign type name is
  required."` on the project-type create validator, the `Country` aggregate summary (it describes a
  campaign type and contains a `that … that` fragment left by a find/replace), and the
  `CreateCountriesRequest` doc comment.
- Rename `CreateCountriesCommand.Types` to `Countries`. It is an Application-layer record property;
  the HTTP contract is `CreateCountriesRequest : List<CreateCountryItem>`, a top-level JSON array, so
  no request payload changes.
- Cover the regression: a 121-character country name is rejected by both country validators.

Deliberately excluded: normalising all catalogues to a single length (would need migrations and a
product decision no spec authorises), a domain length guard (no caller bypasses the validators —
`grep` for `Country.Create` outside `Application/Features` returns nothing — and it would swap one
500 for another), and a constant for `Code` (the `^[A-Za-z]{3}$` regex and `HasMaxLength(3)` cannot
drift apart in a way that is not already a test failure).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `catalogues`: adds a requirement that a catalogue's name length is defined once and that validation
  rejects what storage cannot hold. No existing requirement text changes — the current specs are
  silent on lengths, which is why the drift was invisible to them.

## Impact

- `Domain/Catalogues/*/Aggregates/*.cs` — 8 files, one constant each; `Country.cs` also gets its
  summary corrected.
- `Infrastructure/Persistence/Configurations/*Configuration.cs` — 8 files, literal to constant.
- `Application/Features/Catalogues/*/Commands/{Create,Update}*/**Validator.cs` — 16 files.
- `Application/Features/Catalogues/Countries/Commands/CreateCountries/CreateCountriesCommand.cs` —
  property rename, plus its handler and validator references.
- `Shared/Talim.Erp.ApiContracts/Srm/Requests/CountryRequests.cs` — doc comment only.
- API behaviour: `POST`/`PUT` of a 121–200 character country name changes from `500` to a `400`
  validation problem. No other route changes.
- No migration: every constant equals the value its column already has. `dotnet ef migrations has
  pending model changes` must confirm this rather than be assumed.
