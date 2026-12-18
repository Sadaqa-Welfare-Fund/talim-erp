## Context

Eight changes, two days, one goal. This records the decisions that shaped the code — the ones a reader would
otherwise have to reverse-engineer, and the ones that were **wrong first** and got corrected, because those are
the ones most likely to be "fixed" back.

## Decisions

### D1 — The classification rule: label vs logic

The rule the whole arc converged on, stated most sharply in `add-red-flag-catalogue`:

> **An extensible label with no domain logic belongs in the database. State machines, typed comparisons and
> scales stay a `SmartEnum`.**

The code today:

```
DATABASE (aggregate, editable at runtime, referenced by Guid)
  Country · Language · ProgramArea · PartnerType · RedFlag
    → a controlled vocabulary an admin curates. Adding "Kenya" is not a code change.

SMARTENUM (compiled, code-controlled)
  PartnerStatus       → a state machine. Draft|Active|Suspended|Archived, guarded transitions.
  DueDiligenceStatus  → a process state, with NotStarted as a real value.
  RiskLevel           → an ordered scale. Low < Medium < High < Critical.
  ProgramAreaRole     → discriminates two species of link row; the domain branches on it.
```

**The test is "does anything read it and decide?"** — not "is it a short list?". `PartnerStatus` is read 11
times in the Domain and gates the birth-status rule and every transition. `RedFlag` is read by the mapper and
the validator, and by nothing else.

**This rule was applied wrongly once, and the correction is the useful part.** `RedFlag` was originally
classified "stays a `SmartEnum`" alongside `PartnerStatus` and `DueDiligenceStatus` — grouped by *shape* (a
flat closed set) rather than by *behaviour*. `add-red-flag-catalogue` caught it: the other two carry real rules,
`RedFlag` carries none. Shape is the wrong axis; behaviour is the right one.

### D2 — Reference by id, through join tables

`partner-catalogue-swap` replaced jsonb arrays of codes with link rows. The reason was never normalisation for
its own sake:

```
BEFORE   Partner.Countries = ["AU","KE"]  (jsonb)
           → a filter is string matching inside a document
           → no referential integrity: "XX" is storable
           → renaming a country orphans every reference

AFTER    PartnerCountries  PK(PartnerId, CountryId)  FK→Countries  INDEX(CountryId)
           → a filter is an index seek
           → an unknown id cannot be stored
           → renaming a row changes one row
```

Partner holds the ids; it never navigates into the catalogue aggregates. Each catalogue is its own aggregate
root with its own bespoke repository — "does this country id exist?" is a Countries rule, answered by
`ICountryRepository`, however many partner slices ask it.

`PartnerTypeId` is the exception in *shape* only: exactly one per partner, so it is a scalar FK column instead
of a link table. Same rule, different cardinality. This is what makes `partnerTypeIds` filter differently (D5).

### D3 — Value type vs link type: two types, not a duplicate

`program-area-assignment-value-object` settled a trap that looks like copy-paste:

```
                value the aggregate speaks in       link row EF persists
Country         Guid                                PartnerCountry
Language        Guid                                PartnerLanguage
RedFlag         Guid                                PartnerRedFlag
ProgramArea     ProgramAreaAssignment (id + role)   PartnerProgramArea (id + role)
```

`ProgramAreaAssignment` and `PartnerProgramArea` carry the same two fields and sit in adjacent files, so the
reflex is "delete one". They are not copies: one is the vocabulary of the domain API, the other is a row. The
other three catalogues have the same pair — their value type is simply `Guid`, so it is invisible.

Program areas need a real value type because a reference carries a role. The rest do not.

### D4 — Served ≠ judged: two statements in one table

`ProgramAreaRole` holds four values that are not four of the same thing:

```
Serves          → what the partner says it does.       Author: the partner.      → profile
RecommendedFor  ┐
CautionFor      ├→ whether we trust it for that area.  Author: a manager.        → compliance
AvoidFor        ┘
```

One table (`PK(PartnerId, ProgramAreaId, Role)` already discriminates), but **two independent sets**: each
setter clears only its own rows. Replacing the claim never touches the judgement, and vice versa. `Serves` is
rejected as a judgement — the validator returns the 400, the aggregate guard is the unbypassable backstop.

Judgements are a **set, not a verdict**: the same area may be `RecommendedFor` *and* `CautionFor`. Nothing
rejects the contradiction, by decision.

This is why the list has **two** program-area filters (D5) and why the partner write surface splits across two
endpoints. It is also the change whose folder was deleted without archiving — the code implements it, the spec
`partner-catalogue-references` still describes the old single-set world, and the delta lives only in git
history.

### D5 — The filters: AND within, membership for partner type

```
?countryIds=AU&countryIds=KE
  → EXISTS(… CountryId=AU) AND EXISTS(… CountryId=KE)      "operates in both"     ← each id narrows
  ✗ NOT  IN (AU, KE)                                        that would be "either" — a different question

?partnerTypeIds=NGO&partnerTypeIds=GOV
  → PartnerTypeId = ANY(…)                                  "is either"           ← the exception
```

**The asymmetry is forced, not chosen.** A partner references many countries but has exactly one type (D2), so
ANDing two type ids is unsatisfiable — it would return an empty page for every multi-value request, silently,
and read as a bug. Membership is the only multi-value semantic a single-valued reference *has*.

Program areas get two filters, mirroring D4: `servedProgramAreaIds` (`Role = Serves`) and `judgedProgramAreaIds`
(`Role <> Serves`). A role-blind filter would return "says it delivers Health" and "we said avoid them for
Health" as one answer — remixing on the read side what the write side keeps apart.

**Known gap:** `judgedProgramAreaIds` does not distinguish the role, so `RecommendedFor` and `AvoidFor` match
alike. "Who should we avoid for Health?" is not askable. Additive to fix; the two-filter split is what makes it
addable.

### D6 — The read-only navigations, and why the last change needed no migration

The filters needed to reach the join rows from a query. Two doors, both shut:

```
p.CountryIds.Contains(id)              → Ignore'd + .ToList() → EF throws (no client eval on Where)
EF.Property<…>(p, "_countries").Any(…) → EF in Domain → arch test fails
```

So the aggregate exposes the rows read-only:

```csharp
public IReadOnlyCollection<PartnerCountry> Countries => _countries;   // no .ToList() — that was the bug
//  Query.Where(p => p.Countries.Any(c => c.CountryId == id))
//    → EXISTS (SELECT 1 FROM "PartnerCountries" …)   ← index seek, on an index that already existed
```

**No migration.** The `ef migrations add` probe came back empty: `HasMany(p => p.Countries)` + `HasField`
describes the identical model to the string-mapped version. The schema had been right since D2 — only the
loading was blind.

**This re-added `Partner.ProgramAreas`, which `split-program-area-roles` had removed on purpose**, and the
distinction is thin enough to state plainly: what it removed was `IReadOnlyCollection<ProgramAreaAssignment>` —
a *merged concept* that hid which species a row belonged to. What exists now is
`IReadOnlyCollection<PartnerProgramArea>` — the rows, with `Role` on every one. Nothing is merged. The naming is
the guard: `ProgramAreas` is the links; `ProgramAreaJudgements` still means the narrower thing.

The honest risk: a handler can now hand-roll the merged view again. Accepted — the alternative put the filter in
the repository, where `CountAsync` would stop seeing it and `totalCount` would describe a different query than
the page.

### D7 — The directory returns `{ id, name }`, and the id is the reference

`catalogue-response-id-name` closed a gap that made the whole reference-by-id model unusable: the directory
returned `(Name, Name)` for DB catalogues and never exposed the row's Guid — so a client literally could not
obtain the id it was required to send.

```json
{
  "country":         [{ "id": "9f3c1a7e-…", "name": "Australia" }],   ← Guid: the reference value
  "riskLevel":       [{ "id": "High",       "name": "High" }],        ← code: SmartEnums keep names
  "programAreaRole": [{ "id": "RecommendedFor", "name": "Recommended For" }]
}
```

Both kinds sit side by side and the **shape of the `id` is the tell** — a Guid means a row, a code means a
`SmartEnum`. One envelope, and the client never hardcodes a list.

**Known gap:** the directory still advertises `programAreaRole` with all four values, `Serves` among them, while
`Serves` is rejected as a judgement (D4). The directory has not caught up with the split.

## Risks / Trade-offs

- **`partner-catalogue-references` is stale** in three requirements (D4's world never reached it). The
  `split-program-area-roles` delta exists only in git history. Documented as debt in the proposal rather than
  half-fixed here.
- **The read path is broken today.** `GetByIdAsync` never loads the links, so `GET /api/partners/{id}` returns
  every catalogue reference empty. Tracked in `fix-partner-catalogue-links-not-loaded`. This spec describes the
  *rules*; that change describes the *defect*. They disagree on purpose — the code is what is wrong.
- **The merged view is re-derivable by hand** (D6) → accepted, alternative was worse.
- **`judgedProgramAreaIds` lumps opposite judgements** (D5) → accepted, additive.
- **The directory over-advertises `programAreaRole`** (D7) → accepted; the validator rejects `Serves`.
