## Why

`note-follow-up-task` gave the API everything needed to record that a note describes an incident and to create
the task that chases it, atomically. Nothing in the app can reach any of it: the note modal writes a body and an
owner, and the feed renders neither flag.

This is the surface half — the two checkboxes, the task fields that open under them, and the two things a reader
should see afterwards.

## What Changes

- The note create modal gains **Mark as incident** and **Follow-up required**. Ticking the second opens the task
  fields in the same modal, in place, without a second dialog.
- The follow-up asks for four fields and prefills two:

  | | |
  |---|---|
  | asked | title, task type, due date-and-time |
  | prefilled, editable | priority (`High` when incident is ticked, else `Medium`), assignee (the caller) |
  | never shown | owner (copied from the note), description (the note is it), tags |

- The incident prefill only moves priority **while the field is untouched**. Once the caller picks one, toggling
  the checkbox stops moving it.
- A note written **about a task** cannot carry a follow-up — the checkbox is disabled with the reason. In the
  global feed the owner is picked at write time, so the disable is reactive, and choosing a task after filling
  the fields **preserves them**, collapses the section with a warning, and restores them if another owner is
  picked.
- With **no task types configured** the checkbox is disabled and says so. The note still writes — unlike the
  task modal, where an empty catalogue blocks the whole dialog.
- `NoteEntry` gains an **incident badge** beside the timestamp, and a **follow-up chip** carrying the task's
  status. The chip links to the task only for a caller who can read tasks.
- A note reporting `followUpRequired: true` with no `followUp` renders as *follow-up required*, with no link —
  the API's stated pairing, not a bug to hide.
- Both note stores' `create` grow to carry the new payload. They stay two methods: the locked path reloads the
  record's feed, the open path reloads the filtered page, and that difference is why they are separate.

## Capabilities

### New Capabilities

None. Every rule here belongs to a surface `notes` already owns.

### Modified Capabilities

- `notes`: the create modal gains the two flags and the follow-up fields with their disable rules; the feed
  entry gains the incident badge and the follow-up chip.

## Impact

**Frontend — `layers/notes`**

| File | Change |
|---|---|
| `components/NoteCreateModal.vue` | the two checkboxes, the collapse/restore rule, submit validation, 40rem |
| `components/NoteFollowUpFields.vue` | **new** — the five task fields and their inline errors |
| `components/NoteEntry.vue` | incident badge, follow-up chip |
| `stores/useNotesPanelStore.ts` | `create(body, options)` |
| `stores/useNotesListStore.ts` | `create(body, target, options)` |
| `types/note.ts` | `Note.isIncident` / `.followUpRequired` / `.followUp`; `CreateNotePayload` gains both |
| `constants/note-follow-up.ts` | **new** — the chip's status presentation |
| `__tests__/` | payload shape, the collapse/restore, the disable rules, the chip's three states |

**Reads two shared surfaces it already has access to.** `useCataloguesStore` for `taskType` and `taskPriority`,
and `UserPicker` from `layers/identity` — both already used across layer boundaries.

**Duplicates the task modal's five fields rather than extracting them**, which follows the rule this repo wrote
down rather than breaking it: `note-owner.ts` says of its twin, *"NOT shared with it, and not by oversight:
`access.ts` states the rule the app chose — each layer owns the shape of the references it reads."* The needs
differ anyway — no owner, no description, no tags.

**A permission decision, recorded rather than enforced.** `POST /api/notes` is gated on `srm:notes.manage`
alone, so a caller without `srm:tasks.manage` can create a follow-up task and notify its assignee. Accepted:
the task's owner is copied from the note, so this reaches no record the caller could not already write to, and
every task *mutation* stays behind `tasks.manage`. What it does allow is queuing work onto any active user with
no way to undo it — there is no task delete anywhere in the API. Closing it would need conditional,
payload-dependent authorization, a pattern this codebase has nowhere; the checkbox is therefore **not** gated on
`tasks.manage`, because hiding it would be a courtesy the endpoint does not enforce.

**Out of scope**

- Filtering or counting notes by incident. The flag renders; no filter reads it.
- Any task surface. The created task appears in `/tasks` as an ordinary task, showing nothing about its origin —
  `TaskDto` carries no source note, by the backend change's own decision.
- Adding a follow-up to an existing note. The API has no such route; a note is append-only.
