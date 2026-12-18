/**
 * The follow-up section's WORKING STATE, as the modal holds it while the caller
 * types — distinct from `CreateNoteFollowUp`, which is what goes on the wire.
 *
 * THE TYPES DIFFER ON PURPOSE, in three places:
 *
 *   dueAt            Date | null here, an ISO string on the payload.
 *                    AppDatePicker binds a Date; the API takes a timestamp. The
 *                    conversion happens once, at submit.
 *   taskTypeId       nullable here, required there. A form starts empty; a
 *                    payload the endpoint accepts cannot.
 *   assigneeUserId   undefined here, required there. Same reason — and
 *                    `undefined` rather than `null` because that is what
 *                    `UserPicker` binds.
 *
 * A single shared type would have to be the loose one, and the payload would
 * then describe requests the endpoint refuses. Two types, one conversion, and
 * the compiler refuses an incomplete form reaching the wire.
 *
 * HELD BY THE MODAL, not by `NoteFollowUpFields`, so that collapsing the section
 * — which happens whenever the caller picks a task as the note's owner —
 * unmounts the fields without discarding what was typed in them.
 */
export interface NoteFollowUpForm {
  title: string
  taskTypeId: string | null
  /** A Date, from the picker. Serialised with `toISOString()` at submit. */
  dueAt: Date | null
  /** Prefilled from the incident flag while untouched; see the modal. */
  priority: string | null
  assigneeUserId: string | undefined
}

/**
 * The API's default when `priority` is omitted, and this form's starting value.
 * Shown rather than hidden, so the caller sees what will be recorded instead of
 * discovering it afterwards — `TaskCreateModal` states the same rule for the
 * same field.
 */
export const DEFAULT_FOLLOW_UP_PRIORITY = 'Medium'

/**
 * What the priority moves to when the note is marked as an incident — while the
 * caller has not chosen one themselves.
 *
 * A SUGGESTION, NOT A DERIVATION. The server does not infer priority from the
 * incident flag, deliberately: whatever the field shows is what is sent. That is
 * what makes this safe to prefill and what makes overwriting a deliberate choice
 * unacceptable — the control would then be lying about what gets recorded.
 */
export const INCIDENT_FOLLOW_UP_PRIORITY = 'High'

export function blankFollowUpForm(): NoteFollowUpForm {
  return {
    title: '',
    taskTypeId: null,
    dueAt: null,
    priority: DEFAULT_FOLLOW_UP_PRIORITY,
    assigneeUserId: undefined,
  }
}
