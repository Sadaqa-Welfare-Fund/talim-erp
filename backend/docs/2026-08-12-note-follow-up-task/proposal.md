## Why

Writing down that something went wrong and arranging for somebody to chase it are one act for the person doing
it, and two records for the system. Today the second half has nowhere to live: a note carries no incident flag,
and a task written afterwards carries no trace of what prompted it. The legacy schema had `isIncident`,
`followUpRequired`, `followUpDate`, `followUpTime` and `followUpType` on the note row and **created no task at
all** — the follow-up was three loose columns nobody owned, nothing chased, and no state ever closed.

This change gives the note the two facts it should record and turns the follow-up into a real task, created in
the same transaction and linked back to the note that caused it.

**This change is backend only.** The modal that collects the two checkboxes and the task fields is a separate
frontend change and is deliberately not scoped here.

## What Changes

- The `Note` aggregate gains two stored facts: `IsIncident` and `FollowUpRequired`. Both are set at creation and
  never change, like everything else on this append-only aggregate.
- **BREAKING (spec, not API):** `note-persistence` currently states *"A note SHALL carry no title, no category,
  no rating and no follow-up."* The follow-up half of that sentence is reversed here, deliberately and with a
  recorded reason. The category and rating halves stand — they feed a computed score and still belong to
  `PartnerAssessmentRating`.
- `POST /api/notes` accepts `isIncident`, and an optional follow-up block carrying the fields a task needs:
  title, task type, due date, priority and assignee. When the block is present, the endpoint creates the note
  **and** a task, in one transaction.
- The follow-up task is owned by the **same record the note is about** — the note's owner is copied to the task.
- `TaskItem` gains a nullable `SourceNoteId`, the provenance link. It is written only by the note endpoint;
  `POST /api/tasks` does not accept it.
- A note whose owner is a **task** cannot carry a follow-up: a task cannot own a task, so there is no owner to
  copy. The request is refused with a validation error rather than silently dropping the follow-up.
- `NoteDto` gains `isIncident`, `followUpRequired`, and `followUp: { taskId, title, status } | null` — resolved
  for a whole page in one lookup, alongside the reference names the list already resolves.
- `followUp` is null while `followUpRequired` is true when no task points at the note. The note keeps its
  record of the fact even if the task it caused is gone.

## Capabilities

### New Capabilities

- `note-follow-up-task`: The cross-aggregate rule — a note write may create one task atomically, the task
  inherits the note's owner, the link points from task to note, and a note owned by a task may not carry one.
  Neither `note-api` nor `task-api` owns this rule alone, which is why it is its own capability.

### Modified Capabilities

- `note-persistence`: the aggregate gains `IsIncident` and `FollowUpRequired`; the "no follow-up" clause is
  replaced with the narrower rule that a note carries no judgement that feeds a score.
- `note-api`: the write accepts the incident flag and the optional follow-up block and reports its validation
  failures; the read returns the two flags and the resolved follow-up reference.
- `task-persistence`: `TaskItem` gains a nullable `SourceNoteId` with a foreign key to Notes, indexed so the
  notes list can resolve a page of follow-ups in one query.

## Impact

**Backend — SRM module**

| Area | Change |
|---|---|
| `Domain/Notes/Aggregates/Note.cs` | two properties, two `Create` parameters, the class doc's "no incident flag" paragraph rewritten |
| `Domain/Tasks/Aggregates/TaskItem.cs` | `SourceNoteId` property + `Create` parameter |
| `Infrastructure/Persistence/Configurations` | two note columns; the task FK and its index |
| Migration | one, adding three columns and one index |
| `CreateNoteCommand` + validator + handler | the follow-up block; task-type/assignee/priority checks; the task-owner refusal; `TaskItem.Create` in the same handler |
| `NoteDto`, `NoteResponse`, `NoteMappers` | three new fields |
| `NoteReferenceNames` + resolver | a follow-up lookup for the page |
| `ITaskRepository` | `ListBySourceNoteIdsAsync` |
| `ITaskTypeRepository`, `IUserDirectory` | already injected into the task handler; now also needed by the note handler |

**Transaction shape.** `Note` and `TaskItem` are both in `SrmDbContext`, so one `ITransactional` command writes
both and `TransactionBehavior` commits them together. Golden rule #1 is satisfied, not bent.

**An inherited side effect, worth naming.** `TaskCreatedNotificationDomainEventHandler` notifies the assignee of
every new task and does not suppress self-assignment — its sibling states that "a user who reassigns a task to
themselves is notified like any other assignee". Since the follow-up's assignee will usually be the note's
author, writing a note with a follow-up will email and inbox-notify the writer about their own task. This change
does not introduce that behaviour but makes it common. Suppressing it is a separate decision and is out of scope.

**Out of scope, stated so it is a decision rather than an omission**

- The note modal, the two checkboxes and the task fields — a separate frontend change.
- Filtering or counting notes by incident. The flag is stored and returned; `GET /api/notes` grows no
  `isIncident` parameter and the statistics strip grows no bucket.
- Exposing the source note on `TaskDto`. The column supports that read; nothing reads it yet.
- Adding a follow-up to a note after the fact. A note is append-only and has no update path, so both flags and
  the link are creation-time or never.
