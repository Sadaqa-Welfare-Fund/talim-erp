# Tasks — note-follow-up-form (frontend only)

## 1. Types and payload

- [x] 1.1 Add `isIncident`, `followUpRequired` and `followUp: NoteFollowUpRef | null` to `Note` in
      `layers/notes/types/note.ts`, with `NoteFollowUpRef { id, title, status: { id, name } }`.
- [x] 1.2 Document on `followUp` that null with `followUpRequired: true` is a **real state**, not an
      inconsistency, and that the two are not derivable from each other.
- [x] 1.3 Add `isIncident` and an optional `followUp` block to `CreateNotePayload`. Model it as one nullable
      object, mirroring the endpoint — five independently optional fields would describe payloads it refuses.
- [x] 1.4 Note on the follow-up type that `dueAt` is a full timestamp, unlike `createdFrom`/`createdTo` on
      `NotesListParams` which bind `DateOnly` — the two date shapes on this one API are a live trap.

## 2. Follow-up fields component

- [x] 2.1 Create `layers/notes/components/NoteFollowUpFields.vue`: title, task type, due, priority, assignee,
      with `v-model` over one object and per-field `invalid` props.
- [x] 2.2 Head the file with why it duplicates `TaskCreateModal`'s fields rather than sharing them
      (`design.md` Decision 1) — and that the needs differ: no owner, no description, no tags.
- [x] 2.3 Use `DatePicker` with `show-time` + `hour-format="24"`, and **carry the overdue comment across** from
      `TaskCreateModal`: a date-only value serialises to midnight, which east of UTC has already passed.
- [x] 2.4 Task type from `useCataloguesStore().options('taskType')`; priority from `options('taskPriority')`;
      assignee through `UserPicker` (active users only, which is the API's own rule).
- [x] 2.5 Two-column layout on `md:`, title full width — matching `TaskCreateModal`'s grid for the same fields.

## 3. Modal — the two controls

- [x] 3.1 Widen `NoteCreateModal` to `40rem` and note that the body stays full width in both modes.
- [x] 3.2 Add the incident and follow-up checkboxes below the body, both off by default and both reset in
      `onShow` alongside the existing fields.
- [x] 3.3 Call `cat.ensureLoaded(['taskType', 'taskPriority'])` in `onShow`, as `TaskCreateModal` does.
- [x] 3.4 Render `NoteFollowUpFields` under the checkbox when the follow-up is requested and available.

## 4. Modal — the disable rules

- [x] 4.1 Compute a single `followUpBlockedReason: string | null` covering both causes — the owner is a task,
      and the task type catalogue is empty — so the control has one disabled path and one message slot.
- [x] 4.2 Locked mode: the reason is fixed at open when `ownerKind === 'task'`.
- [x] 4.3 Open mode: the reason follows `pickedKind` reactively.
- [x] 4.4 An empty task type catalogue disables **only** the follow-up. Assert in the same place that the body
      and its submit are untouched — this is where it differs from `TaskCreateModal`, deliberately.
- [x] 4.5 Do **not** gate the checkbox on `srm:tasks.manage` (`design.md` Decision 6), and leave a comment
      saying so, since hiding it looks like the safer default and is not.

## 5. Modal — preserve, collapse, restore

- [x] 5.1 Hold the follow-up form state outside the `v-if`, so collapsing does not unmount and discard it.
- [x] 5.2 When the owner becomes a task, collapse the section and show the reason — do not clear the fields and
      do not block the owner change.
- [x] 5.3 Restore the section, with its values, when a non-task owner is chosen again.
- [x] 5.4 Omit `followUp` from the payload entirely while blocked, so a collapsed section cannot leak a request
      the server refuses.

## 6. Modal — priority prefill

- [x] 6.1 Prefill priority: `High` when incident is ticked, `Medium` otherwise.
- [x] 6.2 Track whether the caller has chosen a priority; once they have, the incident control SHALL NOT move
      the field — in either direction.
- [x] 6.3 Comment the rule at the watcher: a prefill that overwrote a deliberate choice makes an editable
      control a lie about what will be recorded.

## 7. Modal — submit

- [x] 7.1 Keep the body's disabled-submit rule; add submit-time validation for the follow-up with per-field
      errors and `scrollToFirstProblem()`, following `TaskCreateModal`.
- [x] 7.2 Document the two styles where they meet, with the reason each is right for its own field
      (`design.md` Decision 3).
- [x] 7.3 On failure keep **everything** — body and every follow-up field — not just the body.
- [x] 7.4 Reset both flags and the follow-up state in `onShow`.

## 8. Stores

- [x] 8.1 `useNotesPanelStore.create(body, options?)` — carry `isIncident` and `followUp` into the payload.
- [x] 8.2 `useNotesListStore.create(body, target, options?)` — same.
- [x] 8.3 Leave the two separate and restate why at both call sites: the panel reloads the record's feed
      carrying its `related` widening, the list reloads the filtered page without resetting to page one.

## 9. Feed entry

- [x] 9.1 Add the incident badge to `NoteEntry`, beside the timestamp on the author line.
- [x] 9.2 Add `layers/notes/constants/note-follow-up.ts` for the chip's status presentation, reading from the
      note's own status reference rather than re-deriving it.
- [x] 9.3 Render the follow-up chip with its status; link to `/tasks/{id}` **only** when
      `useSrmAccess().canRead('tasks')`, and render without a link otherwise.
- [x] 9.4 Render `followUpRequired: true` with `followUp: null` as the requirement alone — no status, no link.
- [x] 9.5 Update the "the owner chip is the ONLY link on an entry" comment: there are now two, and the second is
      conditional.

## 10. Tests

- [x] 10.1 Payload: no follow-up requested → no `followUp` key; requested → the object with all five fields.
- [x] 10.2 Payload: `isIncident` travels independently of the follow-up, in both directions.
- [x] 10.3 Ticking then unticking the follow-up leaves no `followUp` in the request.
- [x] 10.4 **Preserve/collapse/restore**: fill the fields, pick a task owner, assert collapsed and the values
      retained; pick a partner, assert the values are back.
- [x] 10.5 A collapsed follow-up is omitted from the payload while the note still writes.
- [x] 10.6 Locked mode with `ownerKind: 'task'` opens with the control disabled and a reason.
- [x] 10.7 An empty task type catalogue disables the follow-up and leaves the body submittable.
- [x] 10.8 **The prefill trap**: choose a priority, then tick incident — the field must not move. Both
      directions. Without this test the bug is invisible on every path but the one that matters.
- [x] 10.9 Incident prefill DOES move the field while it is untouched.
- [x] 10.10 Submit with an incomplete follow-up issues no request and names the offending field.
- [x] 10.11 A refused write keeps the body and every follow-up field.
- [x] 10.12 `NoteEntry`: incident badge shown and absent per the flag.
- [x] 10.13 `NoteEntry`: the chip's three states — live follow-up with a link, live follow-up without task read
      access and no link, and required-with-nothing.

## 11. Verification

- [x] 11.1 `pnpm typecheck` and `pnpm lint` clean; the notes layer's tests green.
- [ ] 11.2 Manual: write a note with a follow-up from a partner's Notes tab; confirm the chip appears and the
      task shows up in that partner's Tasks tab.
- [ ] 11.3 Manual: from `/notes`, fill a follow-up, switch the owner to a task and back — confirm nothing is
      lost and the warning reads clearly.
- [ ] 11.4 Manual: dark mode and mobile width for the taller modal, and keyboard focus order through the
      checkboxes into the follow-up fields.
