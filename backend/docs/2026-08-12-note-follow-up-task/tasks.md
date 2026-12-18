# Tasks — note-follow-up-task (backend only)

## 1. Domain — Note

- [x] 1.1 Add `IsIncident` and `FollowUpRequired` (`bool`, private setters, default false) to `Note`, with
      parameters on `Note.Create` defaulting to false. No setters afterwards — the aggregate stays append-only.
- [x] 1.2 Rewrite the "A note carries no judgement" paragraph in the `Note` class doc: keep the rating/category
      exclusion, name the narrowed rule (*no judgement that feeds a computed score*), and record that the
      incident flag is a deliberate reversal with its counter-argument, per `design.md` Risks.
- [x] 1.3 Unit tests in `Talim.Erp.Srm.Domain.UnitTests`: both flags round-trip through `Create`, both default
      to false, and neither is settable after construction.

## 2. Domain — TaskItem

- [x] 2.1 Add `SourceNoteId` (`Guid?`, private setter) to `TaskItem` and an optional `sourceNoteId` parameter on
      `TaskItem.Create`, set at construction only.
- [x] 2.2 Document on the property that it is **provenance, not ownership** — it plays no part in
      `RequireExactlyOneOwner` — and why the link is held here rather than as a sixth `Guid?` on `Note`
      (`design.md` Decision 2).
- [x] 2.3 Unit tests: a task with a source note and exactly one owner is accepted; the source note does not
      satisfy the owner rule on its own; a task created without one has it absent.

## 3. Persistence

- [x] 3.1 Configure `IsIncident` and `FollowUpRequired` in the Note configuration — non-null, default false.
- [x] 3.2 Configure `SourceNoteId` in the Task configuration: FK to `Notes(Id)`, restrict-on-delete, indexed.
- [x] 3.3 Add the migration (three columns, one index, no backfill) and confirm it is additive only.
- [x] 3.4 Integration test in `Talim.Erp.Srm.Infrastructure.IntegrationTests`: a note with both flags and a task
      with a source note round-trip through a fresh context.
- [x] 3.5 Integration test: retracting a note leaves the referencing task intact and the FK unviolated (the soft
      delete is what makes restrict-on-delete safe).

## 4. Repository

- [x] 4.1 Add `ListBySourceNoteIdsAsync(IEnumerable<Guid> noteIds, CancellationToken)` to `ITaskRepository` and
      implement it in `TaskRepository`.
- [x] 4.2 Integration test: it returns only tasks whose source note is in the set, and an empty result for ids
      nothing points at.

## 5. Write path

- [x] 5.1 Add `NoteFollowUpInput` (title, task type id, due at, assignee user id, optional priority) and extend
      `CreateNoteCommand` with `bool IsIncident = false` and `NoteFollowUpInput? FollowUp = null`.
- [x] 5.2 Extend `CreateNoteCommandValidator`: the inner follow-up rules under
      `.When(c => c.FollowUp is not null)` — title required and bounded at `TaskItem.MaxTitleLength`, due at
      required, task type id and assignee id non-empty, priority parsed only when supplied (mirroring
      `CreateTaskCommandValidator`).
- [x] 5.3 Add the stateless refusal to the validator: a follow-up together with `TaskId` as the owner. It is a
      payload-only rule, so it belongs beside the exactly-one-owner rule rather than in the handler.
- [x] 5.4 Inject `ITaskTypeRepository` into `CreateNoteCommandHandler`; verify the task type exists and the
      assignee names an active user (reusing the already-injected `IUserDirectory`), each reported as a
      validation error naming its own field.
- [x] 5.5 Construct both aggregates in the handler: `Note.Create(...)` with the two flags, then
      `TaskItem.Create(...)` with the note's owner copied across, `sourceNoteId: note.Id`, priority defaulting
      to `Medium` exactly as `CreateTaskCommandHandler` does, and no description.
- [x] 5.6 Confirm the handler does **not** derive priority from `IsIncident` (`design.md` Decision 6) and leave
      a comment saying so, since the frontend prefill makes it a tempting addition.
- [x] 5.7 Endpoint request contract: `isIncident` and the nested `followUp` object, mapped onto the command.

## 6. Read path

- [x] 6.1 Add `isIncident`, `followUpRequired` and a nullable follow-up reference (`id`, `title`, `status`) to
      `NoteDto`, the API response contract and `NoteMappers`.
- [x] 6.2 Extend `NoteReferenceNames` with a follow-up map keyed by note id — it carries title and status, so it
      cannot ride the existing id→name dictionary.
- [x] 6.3 Extend `NoteReferenceNameResolver` to call `ListBySourceNoteIdsAsync` for the page, **skipping the
      call entirely** when no note in the page has `FollowUpRequired`, matching how the four unused owner kinds
      are already skipped.
- [x] 6.4 Confirm both read surfaces carry the new fields: the list, and the note returned by `POST /api/notes`
      (they share one DTO, so this is a check rather than a second mapping).

## 7. Application tests

- [x] 7.1 `Talim.Erp.Srm.Application.UnitTests`: a note write with no follow-up creates no task and behaves as
      before.
- [x] 7.2 A note write with a follow-up produces both aggregates, the task owned by the note's owner and
      carrying `SourceNoteId`.
- [x] 7.3 An unknown task type and a deactivated assignee are each rejected with a validation error naming that
      field, and **no note is written** — the atomicity claim, not just the task's.
- [x] 7.4 A follow-up on a note owned by a task is rejected and nothing is written.
- [x] 7.5 A note marked as an incident with an explicitly low priority produces a low-priority task.
- [x] 7.6 Owner inheritance covers all four permitted kinds (partner, campaign, project, contact).
- [x] 7.7 Read: a page mixing notes with and without follow-ups resolves each correctly; a note whose task is
      absent reports `followUpRequired` true with no follow-up reference.

## 8. Integration

- [x] 8.1 `Talim.Erp.Modules.IntegrationTests`: `POST /api/notes` with a follow-up commits both rows in one
      transaction — assert both exist afterwards, and that a rejected follow-up leaves neither.
- [x] 8.2 Assert `POST /api/tasks` records no source note whatever the payload contains.
- [x] 8.3 `GET /api/notes` returns the follow-up as `{ id, title, status }` and the two flags.

## 9. Documentation and verification

- [x] 9.1 Update `backend/docs/API.md` for the note write payload and the note response shape.
- [x] 9.2 Build clean with `TreatWarningsAsErrors=true`; full backend test suite green.
- [ ] 9.3 Manual: write a note with a follow-up against a partner via curl; confirm the task appears in
      `GET /api/tasks` for that partner and the note reports it.
- [ ] 9.4 Manual: confirm the assignee receives the task-created notification, and record whether the
      self-notification (`design.md` Risks) is acceptable in practice or needs its own change.
