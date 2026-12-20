> **Updated 2026-07-30 to describe the system as it is now, not as this change left it.**
> Two later changes moved rules recorded here: `add-note-task-reference` made a task a fifth owner, and
> `require-exactly-one-owner-on-note-and-task` made naming an owner mandatory. Updated in place rather than kept
> as a 2026-07-29 record — the point-in-time version is `openspec/changes/archive/2026-07-29-add-srm-notes`.

## Context

The smallest aggregate this module has built. Most of it is `sadaqa_erp`'s `PurchaseOrderNote` with our
polymorphic owner bolted on, and the parts that are ours follow rules already written down. This design records
the four choices that were real, and the two places Note deliberately does not look like its siblings.

## Decisions

### The author is a domain field, not the audit column

`AuthorUserId` is a required `Guid`, guarded in the factory. It is **not** `CreatedBy`.

The same reasoning that split `AssigneeUserId` from `CreatedBy` on a task applies harder here. A task's assignee
is business data because you filter and reassign by it; a note's author is more than that — *"Ana observed X"*
**is** the record. Strip the author and nothing is left worth keeping.

Three concrete reasons the audit column cannot carry it:

```
CreatedBy is string?   → a domain invariant cannot rest on a value the domain never writes
CreatedBy may be null  → background work produces unattributed audit; an unauthored note is nonsense
CreatedBy is a trace   → the retraction rule reads the author; a rule reading audit is a smell
```

`sadaqa_erp` reached the same conclusion three separate times, each with the audit column available and unused:
`PurchaseOrderNote.AuthorId`, `IncidentReport.ReportedById`, both on `AuditableAggregateRoot`.

### Append-only, with retraction — and why that is not a contradiction

```
EDIT     ✗   no Update method, no PUT endpoint. Immutable by absence of surface.
RETRACT  ✓   author only. Wrong note? withdraw it and write another.
```

Immutability alone has an obvious objection — a typo lives forever. `sadaqa_erp` answers it by pairing
append-only text with an author-only delete, and that pairing is what makes the model liveable. The text of a
note is never rewritten, so a reader can trust that what it says is what was said; but nothing forces a mistake
to stay visible.

### Retraction is a soft delete, and nothing reads a retracted note

```
DELETE /api/notes/{id}
   └─ repository.DeleteAsync(note)      → Remove() stages
        └─ TransactionBehavior commits
             └─ SoftDeleteInterceptor    → UPDATE IsDeleted = true, never a SQL DELETE
                  └─ global query filter → every read already excludes it, no query code
```

Three options were considered:

| | Model | Verdict |
|---|---|---|
| Hard delete | `sadaqa_erp`'s choice — `PurchaseOrderNote` is `AuditableAggregateRoot`, so the row is gone | Loses the record entirely; SRM has no hard delete anywhere |
| Soft delete, still readable | Retracted note visible and marked, with who/when | Needs the first `IgnoreQueryFilters` in the repo and a field whose value is always the author |
| **Soft delete, hidden** | Row survives, invisible to the API | **Chosen** |

`sadaqa_erp` uses soft delete for exactly two aggregates — `MediaFile` and `Gallery` — and hard-deletes
everything else, notes included. We diverge because the row is worth keeping and costs nothing to keep: the
interceptor and the filter are already wired for SRM, and neither reads nor writes need to know.

`DeletedOnUtc` and `DeletedBy` are stamped for free and never surfaced. Exposing them would mean answering "who
retracted this", and while only the author may retract, the answer is always the author.

### Load a note by specification, not by `GetByIdAsync`

The retract handler must load the note, and this is the one place the soft delete can surprise:

```
GetByIdAsync(id)      → Ardalis calls EF's FindAsync, which consults the change tracker
                        before querying; how that composes with a global filter is not
                        something to assume on the first ISoftDelete in the module

NoteByIdSpecification → a plain LINQ query, so the filter applies, always
```

With the specification, retracting an already-retracted note is a `404` — a retracted note does not exist, which
is the answer the capability states. A ten-line file buys a behaviour that is defined rather than inherited, on
the module's first use of a mechanism nobody here has exercised.

### One DTO, and no single-read endpoint

Every other SRM aggregate carries `XDto` **and** `XListItemDto`, and every one has a reason: a task row hides
its block paperwork, a project row hides its money context, a partner row joins no catalogue link table. A note
has a body, an author, one owner reference and its timestamps — **eight fields, none of them expensive.**
(The owner is one of five candidate columns, exactly one of which is ever set; a page therefore resolves one
owner lookup and skips four.)

Splitting them would be ceremony, and a `GET /{id}` would be a second way to read what the list already returns
whole. So the list is the read surface, and the filters carry the weight a single-read endpoint would otherwise
take.

This is a deliberate divergence from four siblings. Recorded here so it reads as a decision rather than an
omission.

## Risks / Trade-offs

- **First `DELETE` in SRM.** Every other aggregate cancels, archives or deactivates rather than deleting, so the
  verb is new to this module's vocabulary. It is honest — the resource does leave every read — and it matches
  the reference implementation. The alternative, `POST /{id}/retract`, avoids implying a hard delete at the cost
  of a verb nobody expects on a resource that genuinely disappears.
- **First `ISoftDelete` in SRM.** The plumbing is proven in Notifications (`SoftDeleteInterceptorTests`) and
  already attached here, but this module has never exercised it. The by-id specification above is the mitigation
  for the one behaviour that is not obvious.
- **No `GET /{id}` means a client cannot address one note.** A client that holds a note's id and wants it fresh
  must filter the list. Acceptable while the note is eight fields; the day it grows, the endpoint is additive.
- **A retracted note is unrecoverable through the API.** `SoftDeletableEntity.Restore()` exists and no endpoint
  calls it. Deliberate: un-retracting is a new decision, not an oversight, and nothing suggests it is wanted.

## Migration Plan

One EF migration creating `Notes`. No backfill — the table is new and nothing references it.

## Open Questions

None. `title`, `visibility`, `ratingScore`, `isIncident`, follow-up generation and the rating engine are all
settled as out of scope, with reasons in the proposal.
