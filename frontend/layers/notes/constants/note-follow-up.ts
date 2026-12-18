import type { Note } from '../types/note'

/**
 * How a note's follow-up renders on a feed entry.
 *
 * THREE STATES, and the middle one is the reason this is a function rather than
 * a `v-if` on `note.followUp`:
 *
 *   followUpRequired  followUp    →
 *   ─────────────────────────────────────────────────────────────────
 *   false             null            nothing
 *   true              { … }           the task, its status, a link
 *   true              null            the requirement alone
 *
 * The third is not a broken row. It means a follow-up was called for and the
 * task that answered it is no longer there — the flag is what the note recorded
 * when it was written, the reference is what exists now, and `note-api` states
 * that neither is derivable from the other. Rendering it as a note that needed
 * nothing would rewrite the record.
 *
 * NO STATUS PRESENTATION TABLE HERE, and its absence is deliberate. The status
 * arrives from the API as `{ id, name }` already resolved, so a local map from
 * member name to label would be a second source for a string the server is
 * already sending — the exact drift `NoteRef` avoids by carrying names rather
 * than ids. `layers/tasks` keeps its own severity table for the task surfaces
 * that need colour; a note's chip needs the word, not the colour.
 */

export type NoteFollowUpDisplay =
  /** Nothing to show — no follow-up was recorded as required. */
  | { kind: 'none' }
  /** A follow-up was required and the task exists. */
  | { kind: 'task', id: string, title: string, status: string }
  /** A follow-up was required and no task carries it. */
  | { kind: 'orphaned' }

export function noteFollowUp(note: Note): NoteFollowUpDisplay {
  if (!note.followUpRequired) return { kind: 'none' }
  if (!note.followUp) return { kind: 'orphaned' }

  const { id, title, status } = note.followUp
  return { kind: 'task', id, title, status: status.name }
}

/** The task detail route a live follow-up points at, when the reader may open it. */
export function followUpRoute(id: string): string {
  return `/tasks/${id}`
}
