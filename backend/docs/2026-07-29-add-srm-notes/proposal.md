> **Updated 2026-07-30 to describe the system as it is now, not as this change left it.**
> Two later changes moved rules recorded here: `add-note-task-reference` made a task a fifth owner, and
> `require-exactly-one-owner-on-note-and-task` made naming an owner mandatory. Updated in place rather than kept
> as a 2026-07-29 record — the point-in-time version is `openspec/changes/archive/2026-07-29-add-srm-notes`.

## Why

SRM records what exists — partners, contacts, campaigns, projects — and, since `add-srm-tasks-aggregate`, what
someone has to do. It has nowhere to write down **what someone observed**. A call went badly, a partner asked
for an extension, a site visit turned up something worth remembering: today that has no home.

`frontend-legacy` calls the feature "Notes & Feedback" and models it as one table. **That conflation is the
thing this change refuses.** Two different records are hiding in it:

```
NOTE      "the kickoff went well; weekly delivery agreed"
          an observation. No judgement, no consequence.

FEEDBACK  Communication · Bad · "three unanswered emails"
          a judgement. Feeds a partner's rating.
```

They differ in every dimension that matters: a note has no rating and no category, its author may retract it,
and nothing downstream reads it. Feedback carries a score, is evidence for a partner's standing, and will feed a
rating engine. Building them as one aggregate means every rule is a compromise between two shapes.

**This change is the note half only.** Feedback and the rating engine are their own changes, in that order.

The legacy conflation left visible damage, and none of it is being ported: a `ratingScore` column computed
differently at five call sites (`+1`/`−1` in three, `+5`/`−5` in two) that the rating engine never reads; a
`visibility` field the UI collects and the schema drops; an `isIncident` boolean orthogonal to the rating, so a
note could be `Good` and cost −15 at once.

## What Changes

- **Add the `Note` aggregate** — a body, an author, and **exactly one** of partner, campaign, project, contact or
  task. Nothing else. No title, no category, no rating, no follow-up, no visibility.
  <br>*(As originally shipped this was "at most one of four": a task was not yet an owner, and a note with no
  owner was valid. A task became the fifth owner in `add-note-task-reference`, and naming one became mandatory in
  `require-exactly-one-owner-on-note-and-task` — a note is only ever read from its owner's screen, so an unowned
  one was written once and reachable from nowhere.)*
- **Append-only.** There is no `Update` method and no `PUT` endpoint. A note's text is immutable by absence of
  surface rather than by guard. This is `sadaqa_erp`'s `PurchaseOrderNote` rule, stated in its own docstring:
  *"Notes are append-only. Correcting one means adding another."*
- **Retractable by its author, and only its author.** `DELETE /api/notes/{id}` compares the note's author to the
  requesting user and answers `403` otherwise. Correcting a mistake means retracting and writing again.
- **Retraction is a soft delete.** `Note` derives from `SoftDeletableEntity`, so the row survives and the global
  query filter hides it. Nothing reads a retracted note, and `IsDeleted`/`DeletedOnUtc`/`DeletedBy` are stamped
  for free and **not exposed** — who retracted is not a question the API answers.
- **Three endpoints, one DTO.** Create, list, retract. No `GET /{id}` — the note is eight fields and the list
  carries all of them, so a single-read surface would only duplicate it.
- **The author is a domain field.** `AuthorUserId` is a required `Guid` verified through `IUserDirectory`, not
  the audit `CreatedBy`. A note's author is the record, not a trace of it.

## Dependencies

```
name-srm-user-references   UserRefDto / UserRefResponse and IUserDisplayNameDirectory, so the author
                           comes back as { id, name } (complete, unarchived)
```

## Capabilities

### New Capabilities

- `note-api`: the create, list and retract surface, its filters, the author-only retraction rule and the
  permission gates.
- `note-persistence`: the Notes table, the at-most-one-owner rule, and retraction as a soft delete that hides
  the row without destroying it.

## Impact

**New**
- `Domain/Notes/Aggregates/Note.cs`, `Domain/Notes/Specifications/` (by-id, list)
- `INoteRepository` + `NoteRepository`, `NoteConfiguration`, `DbSet<Note>`
- `NoteDto`, `NoteMappers`, `INoteCatalogueNameResolver` + implementation
- `CreateNote` / `RetractNote` commands, `ListNotes` query (+ validators)
- Three endpoints, requests, responses, `NoteApiRoutes`
- `SrmPermissions.Notes` + two manifest entries
- One migration creating `Notes`

**Modified**
- `SrmDbContext` — `DbSet<Note>`
- `SrmModuleExtensions` — repository and resolver registrations

**Database**
- New `Notes` table: FKs to Partners, Campaigns, Projects and Contacts (all `Restrict`, all nullable), no FK on
  `AuthorUserId` (cross-module), plus the audit and soft-delete columns the base class brings. No backfill.

**Firsts for this module** — both deliberate, both recorded in `design.md`:
- **The first `DELETE` endpoint in SRM.** Every other aggregate cancels, archives or deactivates.
- **The first `ISoftDelete` entity in SRM.** The machinery is already wired — the interceptor is registered in
  `AddSharedKernelInterceptors`, attached in `SrmModuleExtensions`, and `SrmDbContext.OnModelCreating` already
  calls `ApplySoftDeleteFilters()`. Nothing in SRM has used it yet.

**Not affected**
- Tasks. The legacy generates a follow-up task from a note; that linkage is deliberately out of scope (below).
- Partner ratings. Nothing computes anything from a note — a note carries no judgement to compute from.

**Out of scope**
- **Feedback** — rating, category, and the partner it judges. Its own change, and the reason this one is small.
- **The rating engine.** Neither reference computes one: `Partner.RiskLevel` here and `Supplier.Rating` in
  `sadaqa_erp` are both set by a human. The legacy's `calculatePartnerRating` is the outlier. When it comes, it
  reads Feedback, never Notes.
- **Follow-up task generation.** The legacy creates a task from a note with `followUpRequired`. Who that task is
  assigned to, and what happens to it when the note is retracted, are product questions worth their own change.
- **Exposing who retracted a note.** Only the author can retract, so the answer is always the author — the field
  would carry no information until somebody else is allowed to.
- **`title`, `visibility`, `ratingScore`, `isIncident`.** Reasons above.
