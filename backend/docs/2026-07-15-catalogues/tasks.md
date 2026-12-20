## 1. Nothing to implement

This is a retrospective. Every task below is a **verification that the spec matches the shipped code** — not
work to do. They are pre-checked because they were checked against the code while the spec was written.

If any of these ever fails, **the spec is wrong and the code is right**: the code is what shipped, and this
document exists to describe it.

- [x] 1.1 No code change. No schema change. No migration. No test change

## 2. The classification rule holds (design D1)

- [x] 2.1 Database catalogues are exactly: `Countries`, `Languages`, `ProgramAreas`, `PartnerTypes`, `RedFlags`
  — verified in `Domain/Catalogues/`
- [x] 2.2 `SmartEnum`s are exactly: `PartnerStatus`, `DueDiligenceStatus`, `RiskLevel`, `ProgramAreaRole` —
  verified in `Domain/Partners/Enums/`
- [x] 2.3 Each of the four carries logic: guarded transitions · a `NotStarted` process state · an ordered scale ·
  a link-row discriminator. **This is the rule's actual test** — not "is the list short"

## 3. Reference-by-id holds (design D2)

- [x] 3.1 Join tables exist: `PartnerCountries`, `PartnerLanguages`, `PartnerProgramAreas`, `PartnerRedFlags` —
  verified in `PartnerConfiguration`
- [x] 3.2 Each has a composite PK, an FK to its catalogue, and an index on the catalogue id
- [x] 3.3 `Partners.PartnerTypeId` is a scalar FK column — one type per partner, hence the filter asymmetry (D5)
- [x] 3.4 No jsonb array of catalogue codes survives. `BankAccounts` is the only jsonb column, and it references
  no catalogue

## 4. The filters ship and mean what the spec says (design D5)

- [x] 4.1 Six filters live on `GET /api/partners`: `countryIds`, `languageIds`, `servedProgramAreaIds`,
  `judgedProgramAreaIds`, `redFlagIds`, `partnerTypeIds`
- [x] 4.2 AND within a filter — generated SQL is one `EXISTS` per id, verified by inspecting the query, not
  inferred
- [x] 4.3 `partnerTypeIds` is `= ANY(...)` — membership. Covered by its own test so the asymmetry is not
  "fixed" into a bug
- [x] 4.4 Served and judged are disjoint — `Role = Serves` vs `Role <> Serves`, covered against Postgres
- [x] 4.5 An unknown id returns an empty page, not a `400`

## 5. The last change needed no migration (design D6)

- [x] 5.1 `ef migrations add` probe came back **empty** after swapping string-mapped `HasMany("_countries")` for
  `HasMany(p => p.Countries)` + `HasField` — the model is identical
- [x] 5.2 The schema was correct from `partner-catalogue-swap` onward. Only two lines of C# (`Ignore` +
  `.ToList()`) were hiding the indexes. **The single most reusable fact in this arc**
- [x] 5.3 Domain names no EF type — the arch test `Domain_layer_has_no_infrastructure_dependencies` is the check

## 6. Known gaps — recorded, not fixed here

These are true of the code today. They are listed so the spec is not read as claiming otherwise.

- [x] 6.1 **`partner-catalogue-references` is stale** in three requirements: it still describes program-area
  roles as one uniform set. `split-program-area-roles` falsified that, was deleted without archiving, and its
  delta survives only in git history. Not half-fixed here — that would make the spec internally contradictory
- [x] 6.2 **The read path is broken.** `GetByIdAsync` never loads the links, so `GET /api/partners/{id}` returns
  every catalogue reference empty. Tracked in `fix-partner-catalogue-links-not-loaded`. This spec states the
  rules; the code currently violates them on that path
- [x] 6.3 **`judgedProgramAreaIds` does not distinguish the role** — `RecommendedFor` and `AvoidFor` match
  alike. "Who should we avoid for Health?" is not askable. Additive to fix
- [x] 6.4 **The directory over-advertises `programAreaRole`** — all four values including `Serves`, which the
  validator rejects as a judgement. The directory has not caught up with the split

## 7. If this is ever applied

- [x] 7.1 Sync `specs/catalogues/spec.md` and archive. There is no implementation step — a code edit arising
  from this change means the spec drifted from the code, and the code wins
