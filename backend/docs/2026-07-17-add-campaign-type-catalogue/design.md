## Context

This is the well-trodden catalogue path — Country, Language, ProgramArea, PartnerType and RedFlag already walk
it. The design here records only what a reader could not infer by copying `partner-type-catalogue`, and the one
decision that is genuinely a choice.

## Decisions

### Why a database catalogue and not a `SmartEnum`

The classification rule (`add-red-flag-catalogue` D1): *does anything read it and decide?* A campaign type is
read by the mapper and the validator and by nothing else — it gates no rule, drives no branch, orders no scale.
It is a label an admin curates. That is the database side of the line. `CampaignStatus`, by contrast, is a state
machine and stays a `SmartEnum` (see `add-campaign-core`). Same reasoning that split PartnerType (DB) from
PartnerStatus (SmartEnum).

### Bulk create, skip-existing — copied deliberately

The create surface takes a **list** and is idempotent: names already present (case-insensitive) and duplicates
within the request are skipped, persisted in one transaction. This is not gold-plating — it is the established
catalogue contract (`partner-type-catalogue`), and seeding a fresh environment means inserting several types at
once. Matching the shape keeps the catalogue family uniform.

### Uniqueness lives in two places, on purpose

Name uniqueness is enforced by the application layer (the handler skips existing names) **and** a unique index.
The index is the backstop against a race the handler cannot see; the handler is what turns a duplicate into a
skip rather than a 500. Neither alone is sufficient — the same division PartnerType uses.

### Permissions: reuse `srm:catalogues.*`, mint nothing

Reads gate on `srm:catalogues.read`, writes on `srm:catalogues.manage` — the keys every other catalogue already
uses, already declared in `SrmPermissionManifest`. A campaign-type-specific key would fragment the catalogue
permission model for no gain. (`add-campaign-core` mints the campaign-specific keys; the *type* is catalogue
admin, not campaign management.)

## The dependency this change creates

A campaign cannot be created until a campaign type exists — `add-campaign-core` validates `CampaignTypeId`
against this table. That ordering is why the catalogue ships first and alone. A fresh environment seeds campaign
types (via the bulk API) before any campaign is created; the `add-campaign-core` design records the same
dependency from the other side.

## Risks / Trade-offs

- **An unreferenced catalogue, briefly.** Until `add-campaign-core` lands, `CampaignTypes` is a table nothing
  points at. That is the intended cost of the two-change split — the alternative bundles catalogue and core into
  one reviewable unit, which is exactly the wholesale bundle the small-sequential-changes discipline avoids.
