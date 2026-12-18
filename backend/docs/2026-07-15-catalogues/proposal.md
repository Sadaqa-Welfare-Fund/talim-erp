## Why

**This is a retrospective.** Everything here is already built, shipped and green. It exists because the
catalogue work landed as **eight separate changes** over two days, each correct in isolation and each holding
one piece of the reasoning. Nobody can reconstruct *why the code looks like this* without reading all eight —
and one of the eight has already been deleted without archiving, taking its reasoning with it.

The arc had one goal from the start, stated in `partner-catalogue-swap` on day one:

> *"This blocks the real goal — querying and reporting 'partners by country / language / program area' — which
> needs indexed relational joins and referential integrity, not jsonb string matching."*

That goal was only reached in the **last** change, a day later. Everything between was building the road to it:

```
add-srm-catalogues              SmartEnum → DB rows (Country, Language, ProgramArea)
        ↓
catalogues-read-from-db         the directory serves DB rows, so edits are visible
        ↓
partner-catalogue-swap          Partner references by id via join tables  ← "the real goal" named here
        ↓                       (was: jsonb arrays of codes)
catalogue-response-id-name      the directory exposes the Guid, so a client can reference anything
        ↓
add-partner-type-catalogue      PartnerType joins them (FK, scalar column)
add-red-flag-catalogue          RedFlag joins them — correcting an earlier misclassification
        ↓
program-area-assignment-vo      value vs link row — two types, not a duplicate
split-program-area-roles        served ≠ judged: two independent sets  ← deleted, unarchived
        ↓
add-partner-list-catalogue-filters   the filters. The goal, 24h later.
```

The last step took **no migration and no new table** — the schema had been right since `partner-catalogue-swap`.
Two lines of C# (`Ignore` + `.ToList()`) had been hiding indexes Postgres was already maintaining. That is the
single most useful fact in this whole arc, and it is currently discoverable only by reading the eighth
proposal.

## What Changes

Nothing. **No code, no schema, no behaviour.** This change adds one capability spec (`catalogues`) that states
the rules the eight changes settled on, so they are findable in one place and survive the loss of any individual
change folder.

The rules it captures:

- **The classification rule** — what belongs in the database and what stays a `SmartEnum`.
- **Reference-by-id** — join tables and FKs, never embedded values or jsonb codes.
- **The directory contract** — `{ id, name }`, where `id` is the real reference value.
- **The filter semantics** — AND within a filter, membership for partner type, served ≠ judged.
- **The read-only navigation** — why it exists and what it is not.

## Capabilities

### Added Capabilities

- `catalogues`: the cross-cutting rules governing every SRM catalogue and every partner reference to one.
  Deliberately **not** a per-catalogue spec — `country-catalogue`, `language-catalogue`,
  `program-area-catalogue`, `partner-type-catalogue` and `red-flag-catalogue` already document CRUD five times,
  identically. This documents the decisions they share and the ones they cannot see.

## Impact

- **Specs**: `+1` (`catalogues`). No existing spec is modified — this sits above them.
- **Code**: none. If applying this change requires a code edit, the spec is wrong and the code is right; the
  code is what shipped.
- **Tests**: none.

### Relationship to the existing specs

```
catalogues                    ← this: the shared rules, the classification, the reference model
├── country-catalogue         ┐
├── language-catalogue        │  CRUD per catalogue — five near-identical specs
├── program-area-catalogue    ├─ (unchanged; they describe the endpoints)
├── partner-type-catalogue    │
└── red-flag-catalogue        ┘
catalogue-directory           ← the aggregated GET (unchanged)
partner-catalogue-references  ← how Partner holds the references (unchanged, and stale — see below)
partner-list-filters          ← what the list filters by (unchanged, current)
```

### Explicitly out of scope

- **Fixing `partner-catalogue-references`.** It is stale in three requirements: it still describes program-area
  roles as one uniform set, which `split-program-area-roles` falsified. That change was deleted without being
  archived and its delta survives only in git history. **This change does not paper over that** — the stale spec
  stays visibly stale rather than being half-corrected here, which would make it internally contradictory.
  Recorded as debt, not silently absorbed.
- **`fix-partner-catalogue-links-not-loaded`.** The active bug: `GetByIdAsync` never loads the links, so every
  `GET /api/partners/{id}` returns catalogue references empty. It is documented in its own change and
  deliberately **not** described here as if it worked — this spec states what the code *does*, and the read path
  currently does the wrong thing.
- **Per-catalogue CRUD.** Already specified, five times. Not repeated.
- **Re-deriving the deleted `split-program-area-roles` delta.** Its *conclusion* (served ≠ judged, two sets) is
  captured here because the code implements it and the filters depend on it. Its full requirement text is not
  reconstructed — that is the debt above.
