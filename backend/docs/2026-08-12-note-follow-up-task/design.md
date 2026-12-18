## Context

`Note` is the smallest SRM aggregate: a body, an author, and exactly one of five owner references. It is
append-only — no `Update`, no setters, no domain events — and its class documentation states the rule this
change partly reverses:

> A note carries no judgement. No rating, no category, **no incident flag** — those belong to
> `PartnerAssessmentRating`, which is its own aggregate for that reason. The legacy schema conflated the two
> into one table and paid for it with a score column computed five different ways; nothing here feeds a
> partner's rating.

`note-persistence` says the same thing normatively: *"A note SHALL carry no title, no category, no rating and no
follow-up."*

`TaskItem` requires five things to exist — title, due date, task type, assignee, priority (defaulted `Medium`
when absent) — plus **exactly one** owner drawn from partner, campaign, project or contact. Four owners, where a
note has five: **a task cannot be owned by a task.**

Both aggregates live in `SrmDbContext`. Both assign `Id = Guid.NewGuid()` at construction, before any database
round trip.

## Goals / Non-Goals

**Goals:**

- Record on a note that it describes an incident, and that a follow-up was required.
- Create the follow-up task in the same transaction as the note, with a durable link back to it.
- Let a notes read report, for a page of notes, whether each has a follow-up and what state it is in.
- Reverse the "no follow-up" rule deliberately and in writing, rather than by accretion.

**Non-Goals:**

- The frontend modal. Separate change.
- Reintroducing `category`, `rating` or `ratingScore`. Those stay in `PartnerAssessmentRating`.
- Filtering or counting notes by incident.
- Adding a follow-up to an existing note. The aggregate has no update path and gains none.
- Deriving task priority from the incident flag on the server. See Decision 6.

## Decisions

### 1. One command, one transaction — not two commands, not an integration event

The stated problem was ordering: *the note does not exist yet, so there is nothing to hang the task off*. It
dissolves. Both aggregates are in the same `DbContext`, and both mint their own `Guid` at construction, so both
ids are known before either row is written:

```
CreateNoteCommand : ITransactional
  ├─ Note.Create(...)       → id known
  ├─ TaskItem.Create(...)   → id known, SourceNoteId = note.Id
  └─ TransactionBehavior — one commit, both rows or neither
```

This **satisfies** golden rule #1 (a command dirties one module's `DbContext`) rather than bending it. Notes and
Tasks are the same module.

*Alternative rejected — the note handler sends `CreateTaskCommand` through the mediator.* It would reuse the
task handler's reference checks, but nests a command inside a command: the pipeline behaviours run twice, and
`TransactionBehavior` would open inside a transaction it already owns. The cost of not doing this is roughly ten
duplicated lines of reference verification, which is cheaper than a nested pipeline.

*Alternative rejected — publish an integration event and let a subscriber create the task.* Correct if the two
lived in different modules. They do not, and it would trade an atomic write for an eventually-consistent one to
solve a problem that does not exist here.

### 2. The link is `TaskItem.SourceNoteId` — task points at note

The earlier argument for this direction was that the task's `Description` stays empty because the link carries
the context, and only a task→note link lets the task find that context. That argument is real but weaker than it
looked: nothing reads the source note on the task yet, and both directions resolve a page in one equally cheap
`IN` query.

The decisive reason is different, and it is about the note:

```
Note today          PartnerId  CampaignId  ProjectId  ContactId  TaskId
                                                                 └─ "this note is ABOUT that task"

Note with option A  ... + FollowUpTaskId
                          └─ "that task FOLLOWS UP on this note"
```

Two `Guid?` columns on one small aggregate, both pointing at `Tasks`, with opposite meanings, sitting next to
each other. `RequireExactlyOneOwner` would have to know to ignore one of them, and every reader of the class
would have to keep the pair apart forever. The whole documented character of `Note` is *five owner references,
exactly one set*; a sixth task-shaped `Guid` that is not an owner corrodes that.

Putting the link on `TaskItem` costs one nullable column on a class that already carries four such references
and one more concept, and leaves `Note` exactly the shape its documentation describes.

**A real foreign key, restrict-on-delete**, matching how the note's own five owner references are configured.
Safe in both directions: a note is soft-deleted, so its row survives retraction and the constraint never fires.
Indexed, because the notes list resolves follow-ups by this column.

### 3. The follow-up task inherits the note's owner; a note owned by a task may not have one

The task is about the same thing the note is about, so the note's owner is copied to the task. No new picker, no
second owner decision, and the two records cannot disagree about their subject.

This works for four of the five owner kinds and breaks on the fifth:

```
note owner    →  task owner
partner       →  partner    ✓
campaign      →  campaign   ✓
project       →  project    ✓
contact       →  contact    ✓
task          →  ✗  TaskItem.RequireExactlyOneOwner accepts only the four above
```

Refused with a validation error. **The refusal lives in the validator, not only in the frontend** — a disabled
checkbox is a courtesy, not a rule, and the endpoint is reachable without it.

*Alternative rejected — the follow-up inherits the source task's owner transitively.* It is expressible: the
source task names exactly one of the four. But it silently relocates the follow-up to a different record than
the note is filed against, so a note on a task about project X produces a task filed under project X with no
visible connection to the task the note was about. Refusing is honest; relocating is surprising.

### 4. `FollowUpRequired` is a stored column, even though the link makes it derivable

If a task points at the note, a follow-up was clearly required — so the column looks redundant. It is not, for
two reasons that both come from the aggregate's character:

- A note is a **record of fact**. "A follow-up was required" is a fact stated at the moment of writing. Deriving
  it from another aggregate's current state makes a historical assertion depend on something that can change.
- If the task is ever removed, the derived answer flips to "no follow-up was required", silently rewriting what
  the note said.

So `FollowUpRequired = true` with `followUp = null` is a representable and meaningful state: it says a follow-up
was called for and the task is no longer there. The read surfaces exactly that rather than hiding it.

### 5. The write takes a nested follow-up block, not five loose nullable fields

```csharp
CreateNoteCommand(..., bool IsIncident = false, NoteFollowUpInput? FollowUp = null)
```

Five independently nullable fields on the command would describe payloads the endpoint rejects — three of the
five set, two absent — and make "is a follow-up being requested?" a question with no single answer. One nullable
object makes presence a single check, and the fields inside it are unconditionally required. `FluentValidation`
applies the inner rules with `.When(c => c.FollowUp is not null)`.

This is the same reasoning `NoteOwnerIds` already uses on the frontend for the owner half of this payload.

### 6. The server does NOT derive priority from the incident flag

The frontend prefills `High` when the incident box is ticked and leaves the field editable. That prefill is a
**frontend** behaviour. If the server also derived it, a caller who deliberately chose `Low` on an incident
would have their choice overwritten, and the editable field would be a lie.

The server keeps the existing `CreateTaskCommand` rule verbatim: priority absent → `Medium`, priority present →
parsed and used.

### 7. Reference verification is duplicated into the note handler, not extracted

`CreateNoteCommandHandler` already injects `IUserDirectory` (for the author) and the four owner repositories. It
gains `ITaskTypeRepository` and reuses `IUserDirectory.IsActiveUserAsync` for the assignee. That is one new
dependency and about ten lines shared in shape with `CreateTaskCommandHandler`.

*Alternative rejected — extract a `TaskCreationService` both handlers call.* A seam built for two callers where
one of them is the only reason it exists. The codebase's pattern is that each handler asks its own questions
through bespoke repositories; following it keeps both handlers readable on their own.

### 8. The follow-up is resolved for a whole page, in the resolver that already does this

`NoteReferenceNameResolver` resolves a page's references with one lookup per reference kind, and **skips the
kinds no row in the page uses** — "four queries a typical page never issues". The follow-up follows the same
rule: if no note in the page has `FollowUpRequired`, no query is issued.

```csharp
ITaskRepository.ListBySourceNoteIdsAsync(IEnumerable<Guid> noteIds, CancellationToken ct)
```

`NoteReferenceNames` grows a follow-up map keyed by note id, because the follow-up needs title **and** status,
not just a name — so it cannot ride the existing id→name dictionary.

### 9. `POST /api/tasks` does not accept `SourceNoteId`

Provenance is asserted by the act that creates the pair, not claimed by a caller afterwards. A task write that
could name any note as its source would let a caller fabricate a link the note never caused, and there is no
rule that could tell the two apart.

## Risks / Trade-offs

**The note write is no longer a small write.** → It now verifies a task type, an assignee and a priority on top
of the author and the owner, and constructs a second aggregate. Accepted: the alternative is two round trips
with a window where the note exists and the task does not — the exact failure the user's question was about.

**A page of notes issues one more query.** → Skipped entirely when no note in the page required a follow-up,
using the mechanism the resolver already applies to the four unused owner kinds.

**The writer notifies themselves.** → `TaskCreatedNotificationDomainEventHandler` notifies every new task's
assignee with no self-assignment suppression, and the follow-up's assignee will usually be the note's author.
Inherited behaviour, made common by this change. Not addressed here; suppressing it is a decision about task
notifications generally, not about notes.

**Reversing a written rule sets a precedent.** → The replacement rule is narrower and stated, not deleted: a
note carries no judgement **that feeds a computed score**. `category`, `rating` and `ratingScore` stay in
`PartnerAssessmentRating` because they feed the number the legacy computed five ways. `IsIncident` feeds nothing
— it is a property of the observation, not a judgement of the partner. The counter-argument, recorded because it
is not frivolous: somebody decided this was an incident, so it is a judgement of a kind. The narrower rule is
the reason it is accepted anyway, and the spec carries it.

**`followUp` null while `followUpRequired` is true.** → Representable by design (Decision 4), not a bug. The
contract states it so no consumer treats the pair as redundant.

**Nine constructor dependencies on `CreateNoteCommandHandler`.** → Already at eight; this adds one. Worth
watching, not worth a seam yet.

## Migration Plan

One migration:

| Column | Table | Shape |
|---|---|---|
| `IsIncident` | `Notes` | `boolean NOT NULL DEFAULT false` |
| `FollowUpRequired` | `Notes` | `boolean NOT NULL DEFAULT false` |
| `SourceNoteId` | `Tasks` | `uuid NULL`, FK → `Notes(Id)` `ON DELETE RESTRICT`, indexed |

Existing rows read as not-an-incident and no-follow-up-required, which is what they are. No backfill. Nothing
existing changes shape, so the migration is additive and reversible by dropping the three columns and the index.

## Open Questions

None blocking. Two recorded for later:

- Should `TaskDto` expose the source note, so a task with an empty description can show what prompted it? The
  column supports it; nothing reads it yet.
- Should task-created notifications suppress self-assignment? Out of scope here, but this change is what makes
  the case common enough to ask.
