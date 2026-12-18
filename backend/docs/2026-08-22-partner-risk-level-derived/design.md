## What already exists

`AssessmentScore` is the model this follows, and most of the hard thinking is already done in it:

- `decimal?` on `Partner`, scale 1–5, rounded to two places. `null` means nobody has rated the partner, and the
  aggregate documents at length why it is never zero.
- One definition of the arithmetic, in `PartnerAssessmentScoreCalculator`, deliberately pure.
- Recomputed by a domain-event handler **inside the transaction of the rating that moved it**, never by a sweep
  or a job — required by the `partner-score-projection` spec.

`PartnerAssessmentScoreProjectionHandlers` carries a comment worth re-reading before touching any of this: the
recompute must live in the event handler and not inline in the command handler, because repositories only
stage. `TransactionBehavior` flushes, drains domain events, flushes again, then commits. An inline recompute
reads pre-write state — **and every test exercising a single write still passes.**

## Thresholds

| Assessment score | Risk level |
|---|---|
| `null` | `Unassessed` |
| `>= 4.0` | `Low` |
| `>= 3.0` | `Medium` |
| `>= 2.0` | `High` |
| `< 2.0` | `Critical` |

Lower bound inclusive: `4.00` is `Low`, `3.99` is `Medium`.

Chosen over midpoint cuts (4.5 / 3.5 / 2.5) because under those, a partner scored 4 on every criterion lands in
`Medium` — not explainable to whoever filled in the form. Under these cuts each band has a whole number that
represents it: all-3s is `Medium`, all-4s is `Low`, all-1s is `Critical`.

The cut points are a business decision, not a technical one. Different values drop in without changing any
structure here.

## Domain

`RiskLevel.ForScore(decimal?)` is the single expression of the table above, and the only place the bands exist
in C#.

`Partner.SetRiskLevel` is deleted. `SetAssessmentScore(decimal?, DateTimeOffset)` derives the level and raises
`PartnerRiskLevelChangedDomainEvent` **only when the band actually changes** — a score moving 4.10 to 4.30 stays
`Low` and writes nothing to the log.

A partner is born `Unassessed`. Not `Low`: nobody has rated it, and `Low` would be a judgement in its favour
that no one made.

### Naming

`RiskLevel.Unassessed` carries the display name **`Not assessed`**, not `Unassessed`.

Every surface that shows a risk level renders `DisplayName` — the compliance panel, the list chip, the detail
header, the risk filter's options, and the activity log line. Naming the member once here is what keeps them
agreeing; the alternative was four components each overriding the same string, and the filter dropdown being
missed.

The id stays `nameof(Unassessed)`. Tone keys, statistics buckets, filter values and every assertion address
that half, and none of them moves.

## Event and activity log

`PartnerRiskLevelChangedDomainEvent` carries the previous level, the new level, the score behind it and
`OccurredOnUtc`. The handler writes one `PartnerActivityLog` row with action `RiskLevelChanged`:

```
Risk level moved from Medium to High (score 2.80).
Risk level moved from Low to Not assessed (no score).
```

The handler threads the event's `OccurredOnUtc` rather than reaching for a clock, so the log row carries the
time of the transition rather than the time of the write.

## Write paths removed

`SetRiskLevel`, `PartnerMappers.ToRiskLevel`, the `riskLevel` field on `CreatePartnerRequest` and
`UpdatePartnerComplianceRequest`, and the catalogue-membership rule in `CreatePartnerCommandValidator` all go.

Removing them orphans `PartnerMappers.Resolve<TEnum>`, `CreatePartnerCommandValidator.CatalogueRule<TEnum>` and
its `IsOptionalCatalogue` helper — each had exactly one caller. They are deleted with the write paths. An
unused private method produces an analyser suggestion rather than a compiler warning, so nothing failed the
build to flag them.

**Not a breaking change on the wire.** `GatewayServiceCollectionExtensions` sets no `SerializerOpts`, no
`UnmappedMemberHandling` and no `RequestDeserializer`, so System.Text.Json's default of ignoring unmapped
members holds and a client still sending `riskLevel` gets no 400. It **is** a source-breaking change for
anything compiling against `Talim.Erp.ApiContracts`, since a positional record parameter was removed; in this
repository that is only the endpoint, which compiles.

Nothing pins the wire behaviour: there is no HTTP test level in this repository. The reliance is recorded in
`CreatePartnerRequest`'s own doc comment, which is where someone reaching for
`UnmappedMemberHandling.Disallow` will meet it.

## Migration

`20260822062456_DerivePartnerRiskLevelFromScore` carries no schema change. Adding the `Unassessed` member
leaves the column a `varchar(20)` holding the member name; the migration exists only to carry the data
statement.

```sql
UPDATE "Partners" SET "RiskLevel" = CASE
  WHEN "AssessmentScore" IS NULL THEN 'Unassessed'
  WHEN "AssessmentScore" >= 4.0  THEN 'Low'
  WHEN "AssessmentScore" >= 3.0  THEN 'Medium'
  WHEN "AssessmentScore" >= 2.0  THEN 'High'
  ELSE 'Critical' END;
```

The stored value is the member **name**, not the display name — `'Unassessed'`, which
`RiskLevel.FromName(v, ignoreCase: true)` materialises.

This `CASE` is unavoidably a second expression of `ForScore`, and **nothing enforces that the two agree**.
`PartnerRiskLevelBackfillTests` keeps a verbatim copy of the statement in its own `BackfillSql` constant, seeds
a partner in every band and asserts each row equals the C# function. That pins `ForScore` against the SQL *as
written in the test* — not against the migration's statement, which the test's `MigrateAsync` runs only over an
empty table. Editing the `CASE` without editing the constant leaves the test green while shipping a wrong risk
level. Same arrangement, and the same limitation, as the `AssessmentScore` backfill in
`20260802103005_AddPartnerAssessmentScore`.

**`Down` is deliberately empty, and this is the paragraph that authorises it.** The hand-picked risk levels this
migration overwrites exist nowhere else — they were never journalled, and no column holds the prior value.
There is nothing to restore. Reverting leaves the derived values in place, which is the only consistent state
available. Anyone uncomfortable with that should take a backup before deploying, not expect the `Down` to help.

The statement raises no domain event and writes no activity-log row: it is raw SQL and never reaches the
aggregate. That is intended — the log records transitions from here on, and restating the whole base's history
as if it happened at deploy time would be a fiction.

### Deployment

The migration writes `'Unassessed'`, a value the previous image's `RiskLevel` SmartEnum does not know, and
`PartnerConfiguration` materialises the column with `FromName`, which **throws** on an unrecognised name.

On a rolling deploy with more than one replica, a still-serving old replica cannot read the rows the new pod's
startup migration has written, and partner reads touching them fail until it goes. Either split the enum member
and the backfill across two deploys, or use a recreate rollout for this release.

## Read paths

No backend read changes. `Unassessed` flows through the list filter, the partner response and the closed
statistics axis unchanged, because it is an ordinary member of an enum those paths already handle.

The statistics axis gains a fifth bucket and `Unassessed` sorts first — it is the first thing a reader of a
risk breakdown should meet.

## Testing

`ForScore` is asserted at every band edge, both sides, plus the absent case. `SetAssessmentScore` is asserted
to raise the event only on a band change. The projector is asserted to thread `OccurredOnUtc` rather than a
clock. `PartnerRiskLevelBackfillTests` scrambles every stored level to `'Critical'` before running the
statement, so a passing assertion proves the statement wrote the value rather than that the derivation had
already left the right one there.

`ci.yml` filters with `FullyQualifiedName!~IntegrationTests`, so the backfill test does not run in CI. It is a
local guard only.

## Out of scope

- Making the thresholds configurable.
- Backfilling activity-log rows for historical transitions.
- Any change to how the assessment score itself is calculated.
