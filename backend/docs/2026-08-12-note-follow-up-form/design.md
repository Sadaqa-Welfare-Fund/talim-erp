## Context

`NoteCreateModal` today is a textarea, a character count, and an owner — a banner when the host names one, a
picker when it does not. Its own documentation states the constraint this change runs into:

> **THE WRITE PATH DIFFERS BY MODE, and that is not incidental.** Locked writes through the PANEL store, which
> reloads the record's feed; open writes through the LIST store, which reloads the filtered page. Routing both
> through one store would leave the other surface stale.

`TaskCreateModal` already asks the five questions a task needs, in a 40rem dialog over `md:grid-cols-2`, with
three pieces of hard-won behaviour worth reading before rewriting any of it:

- an **empty task-type catalogue** is called out in place (*"No task types have been configured yet. One is
  required to create a task."*) because a required select with no options leaves a caller stuck with nothing on
  screen explaining why;
- `show-time` on the due picker is load-bearing — *"a date-only picker serialises to midnight; east of UTC that
  moment has already passed for most of the working day, so a task created 'due today' would arrive overdue"*;
- validation runs **on submit** with inline errors and `scrollToFirstProblem()`, not by disabling the button.

`NoteEntry` states that *"the owner chip is the ONLY link on an entry"*, notes having no detail route.

## Goals / Non-Goals

**Goals:**

- Collect the incident flag and an optional follow-up in the modal that is already open, without a second dialog.
- Make the two states the API distinguishes visible on the feed, including the awkward one.
- Keep the note writable in every case where the follow-up is not available.

**Non-Goals:**

- Refactoring `TaskCreateModal`. It gains nothing here and has four callers.
- Filtering by incident, or surfacing a task's source note on any task surface.
- Gating the checkbox on `srm:tasks.manage`. See Decision 6.

## Decisions

### 1. A new `NoteFollowUpFields.vue`, duplicating the task modal's fields

The five controls exist in `TaskCreateModal`. Extracting them into something both modals use would refactor a
working dialog with four callers, to serve a second consumer that needs **neither owner, nor description, nor
tags** and prefills two of the five differently.

The repo has already ruled on this shape. `note-owner.ts`, about its twin `task-owner.ts`:

> NOT shared with it, and not by oversight: `access.ts` states the rule the app chose — each layer owns the
> shape of the references it reads. The two tables agree today and are free to diverge without either layer's
> consent.

Same argument, same answer. What must **not** be duplicated is the reasoning: the `show-time` comment travels
with the picker, because the bug it prevents is silent.

*Alternative rejected — a route to `/tasks/new` prefilled from the note.* It abandons the single modal the whole
feature is about, and there is no `/tasks/new`; `TaskCreateModal` documents its own absence as deliberate.

### 2. The modal grows to 40rem and the follow-up block is two columns

34rem in one column, plus two checkboxes and five fields, plus the owner picker in open mode, runs past the
viewport. 40rem over `md:grid-cols-2` is what `TaskCreateModal` uses for the same five questions, so the two
surfaces asking them agree on how they look.

The note body stays full width in both. It is the point of the dialog and reads badly in a half-column.

### 3. Two validation styles in one modal, each for its own reason

```
body        →  submit DISABLED while empty      (existing; the condition is self-evident)
follow-up   →  submit enabled, inline errors    (TaskCreateModal's pattern + scrollToFirstProblem)
```

Not an inconsistency to iron out. An empty textarea explains its own disabled button; four blank fields do not,
and a dead button with no message is the worst of the options. This is the pattern `TaskCreateModal` arrived at
for exactly these fields.

### 4. The task-owner refusal: preserve, collapse, restore

In locked mode `ownerKind` is fixed, so a note panel mounted on a task disables the checkbox at open and never
changes. In open mode the owner is picked *after* the fields may already be filled:

```
       fills 5 fields          picks TASK as owner
  ●───────────────────────●───────────────────────●
                          │
                  state PRESERVED
                  section COLLAPSED + warning
                  submit IGNORES it
                          │
                  picks a partner again
                          ▼
                  state RESTORED, section reopens
```

*Alternative rejected — clear the fields.* Silent data loss for a choice made elsewhere in the form.
*Alternative rejected — block the owner change.* The owner is the primary decision; a secondary section must
not veto it.

The payload omits `followUp` entirely while a task is the owner, so the collapsed state cannot leak a request
the server refuses.

### 5. An empty task-type catalogue disables the follow-up, never the note

`TaskCreateModal` lets an empty catalogue block its whole dialog, correctly — a task cannot exist without a
type. Here the note can, and blocking it would make a missing catalogue entry cost the user the thing they
actually came to write.

So: the checkbox is disabled, the reason is stated where `TaskCreateModal` states it, and the body and its
submit are untouched. This is a state that modal has no equivalent of.

### 6. The checkbox is NOT gated on `srm:tasks.manage`

`POST /api/notes` is gated on `srm:notes.manage` alone, so this write creates a task without the task
permission. Hiding the checkbox would suggest a rule the endpoint does not enforce — the same mistake the
task-owner refusal explicitly avoids by living in the validator rather than in a disabled control.

The gap is accepted rather than papered over, and the reasoning belongs here:

| | |
|---|---|
| Bounded by | the task's owner is **copied** from the note, so this reaches no record the caller could not already write to |
| Bounded by | every task *mutation* — edit, reassign, transition, block — stays behind `tasks.manage` |
| Not bounded | the assignee is any active user, and creation notifies them by email and inbox |
| Not bounded | there is no task delete anywhere in the API, so the creator cannot undo it |

Closing it needs authorization that depends on a payload field, which `PermissionPolicy.For(...)` cannot express
and this codebase implements nowhere. Introducing that pattern for one field is the larger change; if the
unbounded halves above ever bite, it is the thing to build.

### 7. The chip is the second link on an entry, and the first conditional one

`NoteEntry` says the owner chip is the only link, notes having no detail route. The follow-up chip makes two,
and unlike the owner chip it is **gated**: it links only when `useSrmAccess().canRead('tasks')`.

That rule is not invented here — the interaction feed already does it, for the same reason: a reader can
legitimately learn that something happened to a record they may not open. Without the grant the chip still
renders, with its status, and simply does not navigate.

Three states, and the middle one is the one to get right:

```
followUpRequired  followUp        renders
─────────────────────────────────────────────────────────────
false             null            nothing
true              { … }           chip: "Follow-up · Pending"  → /tasks/{id}
true              null            "Follow-up required", no link, no status
```

The third is what the API contract insists is meaningful rather than broken: the flag is what the note recorded
at the time, the reference is what exists now.

### 8. `create` grows options on both stores; they stay two

The modal's own comment forbids the obvious simplification. The panel store reloads the record's feed carrying
its `related` widening; the list store reloads the filtered page without resetting to page one. A single store
would leave one surface stale.

Both build the payload through `noteOwnerIds` already, and the new fields join the same object — so the two
copies stay one line apart, which is what makes the duplication safe.

### 9. The incident badge sits beside the timestamp

Where the eye already is when scanning a feed: the author line, after the relative time. Small, not a row-level
treatment — a feed where some rows shout is a feed that is harder to read, and the badge has to survive being
next to the owner chip and the retract control without crowding them.

## Risks / Trade-offs

**The modal is now tall.** → Two checkboxes and five fields under a textarea, plus a picker in open mode. 40rem
and two columns absorb most of it; the dialog scrolls beyond that, which is what `TaskCreateModal` already does.

**Two validation styles in one form could read as an accident.** → Documented in place at the point where they
meet, with the reason each is right for its own field.

**Prefill-while-untouched is a stateful rule that is easy to get subtly wrong.** → It needs one flag ("has the
caller touched priority?") and a test that ticks the incident box *after* choosing a priority. Without that test
the bug is invisible: the field looks right on every path except the one that matters.

**Duplicated fields will drift from `TaskCreateModal`.** → Intended. What must not drift is the `show-time`
reasoning, which travels as a comment rather than as a convention.

**The permission gap is real and is being accepted.** → Decision 6 states exactly what is bounded and what is
not, so a later decision to close it starts from a written position rather than a rediscovery.

## Open Questions

None blocking. One deferred: should a task created from a note show where it came from? The column exists
(`TaskItem.SourceNoteId`); nothing reads it, and `TaskDto` does not carry it. That is a backend change first.
