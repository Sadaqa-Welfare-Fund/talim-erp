## Context

Eight catalogue aggregates each have a name that is length-constrained twice, in two layers, by two
independently typed literals:

```
Application  Create/UpdateXCommandValidator   MaximumLength(N)
Domain       X.Create / X.Rename              Guard.Against.NullOrWhiteSpace only — no length
Infrastructure  XConfiguration                HasMaxLength(M)
Postgres     varchar(M)                       22001 when exceeded
```

Nothing checks `N == M`. Where they disagree, the gap between them is a range of inputs that passes
every application-level check and dies on `INSERT`. Because the backend registers no exception
handler at all, that death is an unhandled 500.

Current state, measured rather than assumed:

| Catalogue | Column | Create validator | Update validator |
|---|---|---|---|
| Country | 120 | **200** | **200** |
| CampaignType | 200 | 200 | 200 |
| ProjectType | 200 | 200 | 200 |
| Currency | 100 | 100 | 100 |
| Language | 120 | 120 | 120 |
| PartnerType | 120 | 120 | 120 |
| ProgramArea | 120 (desc 1000) | 120 (desc 1000) | 120 (desc 1000) |
| RedFlag | 120 | 120 | 120 |

Only Country disagrees, and it disagrees in both validators — the PR comment named only the create
one. The reviewer also asked whether CampaignType and ProjectType share the pattern: they carry the
same 200, but theirs matches their column, so they are consistent and are not bugs.

The same copy-paste that produced the 200 left visible traces: `"Campaign type name is required."` on
the country and project-type create validators, `"Campaign type code is required."` on the country
one, `CreateCountriesCommand(IReadOnlyList<CountryInput> Types)`, a `Country` aggregate summary that
describes a campaign type and contains a `that … that` fragment, and a `CreateCountriesRequest` doc
comment about "a code that collides with a different type".

## Goals / Non-Goals

**Goals:**

- A 121–200 character country name is a 400, not a 500.
- The number that bounds a catalogue name exists in exactly one place, so the two layers cannot drift.
- The text a user sees names the catalogue they are actually editing.

**Non-Goals:**

- Normalising the eight catalogues onto a single length. The 100/120/200 spread is not a defect —
  each matches its own column — and collapsing it means migrations plus a product decision no spec
  authorises. The specs are silent on lengths, so there is nothing to appeal to.
- A domain-level length guard.
- A constant for `Code`.
- Introducing an exception handler for `DbUpdateException`. The absence of one is a real gap and it
  is why this bug is a 500 rather than a 400, but it is a service-wide concern with its own blast
  radius, not a catalogue fix.

## Decisions

**Constant on the aggregate, not in a shared `CatalogueLengths` static.**
Alternatives: a single `CatalogueFieldLengths` class holding all eight; a shared base constant with
per-catalogue overrides; a constant per aggregate. Chosen: per aggregate, because the repo already
does exactly this for the activity-log family — `ProjectActivityLog.MaxDescriptionLength = 500` is
read by `ProjectActivityLogConfiguration` — and following an existing convention needs no defence in
review. A central table would also invite the normalisation this change explicitly declines: once the
eight numbers sit in one file, someone will make them equal.

**Keep each catalogue's current value; only Country's validator moves.**
Alternatives: raise Country's column to 200 (a migration, and it picks 200 on the authority of a
copy-paste), or lower it further. Chosen: lower the validator to 120. 120 is the majority convention,
it is what the column has always held, and the 200 got there by accident rather than by decision —
there is no requirement anywhere asking for 200.

**Rename `CreateCountriesCommand.Types` to `Countries`.**
The wire contract is `CreateCountriesRequest : List<CreateCountryItem>` — a bare top-level array —
so the property name never appears in JSON and the rename cannot break a client. Left alone, it is
the name every future handler and test reads.

**Test the boundary from the validator, not over HTTP.**
The defect is a validator constant, and SRM has no endpoint test host. `Talim.Erp.Srm.Application.
UnitTests` already holds validator tests of exactly this shape (`CampaignTypeValidatorTests`,
`CreateContactCommandValidatorTests`), so the new test belongs beside them: 120 accepted, 121
rejected, asserted against both country validators.

**Do not add a fitness test comparing EF metadata to validator descriptors.**
It was considered: FluentValidation 12.1.1 exposes `IValidatorDescriptor`, and `ILengthValidator`
carries `Max`, so a test could read `context.Model.FindEntityType(...).GetProperty("Name").
GetMaxLength()` and compare. It would even cover catalogues added later. Rejected for now because
traversing `ChildRules` and `RuleForEach` adaptors makes it clever code guarding what the constant
already makes unwriteable. Worth revisiting only if a catalogue appears that bypasses the constant.

## Risks / Trade-offs

- **A country name between 121 and 200 characters exists in a deployed database** → It cannot: the
  column is `varchar(120)` and always has been, so the rejected range was never storable. Nothing to
  migrate or clean up.
- **A client is sending long country names and starts getting 400s** → Those calls are currently
  failing with 500 and writing nothing. The change makes an existing failure legible; it does not
  break a working path.
- **Touching 30+ files inflates an already large PR** → Every edit is one line of the same shape, and
  the reviewer is already in these files — the comment explicitly asked whether sibling catalogues
  share the pattern. A systemic answer closes the thread that a point fix would reopen.
- **A constant is introduced but a configuration keeps its literal, leaving the drift in place** →
  Task 4.2 greps for a remaining numeric `HasMaxLength`/`MaximumLength` on a catalogue name, so a
  half-applied sweep fails the check rather than looking finished.
- **The rename misses a reference and the build catches it late** → It is a compile error, not a
  runtime one; the build in task 4.1 is the gate.

## Migration Plan

None. Every constant is initialised to the value its column already carries, so the EF model is
byte-identical and no migration should be generated. This is a claim to verify, not to assume —
task 4.3 runs the pending-model-changes check.

## Open Questions

- The absence of any global exception handler means an unmapped infrastructure exception reaches the
  client as a bare 500. That is what turned this length mismatch into an unhandled error rather than
  a handled one. Worth raising as its own change alongside the deferred
  `ToProblem`/`ResultStatus` mapping from `fix-catalogue-update-notfound`, since the two are the same
  concern seen from different ends.
