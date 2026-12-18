/**
 * Tone maps for project status and priority, keyed by the backend enum names
 * (which are also the catalogue item ids for these enum-backed catalogues).
 *
 * Both fall back to `neutral` via their accessors, so a value the backend adds
 * later renders as a plain chip rather than an unstyled or broken cell — the
 * label still comes from the catalogue, so it reads correctly regardless.
 */

/** AppStatusChip tones. */
export type Tone = 'primary' | 'success' | 'warn' | 'danger' | 'info' | 'neutral'

const STATUS_TONES: Record<string, Tone> = {
  Draft: 'neutral',
  Proposal: 'neutral',
  Planned: 'info',
  InProgress: 'primary',
  Completed: 'success',
  Rejected: 'danger',
  Cancelled: 'danger',
}

const PRIORITY_TONES: Record<string, Tone> = {
  Low: 'neutral',
  Medium: 'info',
  High: 'warn',
  Urgent: 'danger',
}

export function statusTone(id?: string | null): Tone {
  return (id && STATUS_TONES[id]) || 'neutral'
}

export function priorityTone(id?: string | null): Tone {
  return (id && PRIORITY_TONES[id]) || 'neutral'
}

/**
 * Statuses that are noise in a partner's roster.
 *
 * These rows are DE-EMPHASISED, never removed. The endpoint's `status` filter
 * takes one positive value and cannot express "everything except these two", and
 * excluding them client-side would strip rows from a page the server has already
 * counted — leaving the total and the paginator disagreeing with the screen.
 *
 * One definition so the rule has a single home if a second consumer needs it.
 */
export const MUTED_PROJECT_STATUSES: readonly string[] = ['Cancelled', 'Rejected']

export function isMutedStatus(id?: string | null): boolean {
  return !!id && MUTED_PROJECT_STATUSES.includes(id)
}

/**
 * The "no restriction" choice offered alongside the catalogue's statuses.
 *
 * ITS ID MUST NOT BE EMPTY, and that is the whole reason this lives here rather
 * than inline in the panel. The panel's USelect sits on reka-ui's Select, whose
 * SelectItem refuses an empty-string value — `''` is its "cleared, show the
 * placeholder" value — and throws as soon as the list opens. `null` would
 * render, but USelect's model type has no `null`, so the value has to be a
 * real string. Exporting it keeps the value under test.
 *
 * The underscores keep it from colliding with a catalogue id — for this
 * enum-backed catalogue, ids are the backend's enum names.
 */
export const ALL_STATUSES_OPTION = { id: '__all__', name: 'All statuses' } as const

/**
 * The project lifecycle state machine, mirrored on the client.
 *
 * TWO AXES. This table is the PROGRESS axis (status); the HEALTH axis (isPaused)
 * is orthogonal and handled by `ProjectPauseActions`. The backend owns the real
 * rules and rejects anything illegal with a 400; this table is advisory, so the
 * UI only ever OFFERS legal moves. A rejection means the local status was stale
 * and the caller resyncs.
 *
 *   Draft ──Submit──▶ Proposal ──Approve*──▶ Planned ──Start*──▶ InProgress ──Complete*──▶ Completed
 *     │                  │ Reject⚠
 *     │                  ▼
 *     │              Rejected
 *     └────────────── Cancel (any non-terminal) ──────────────▶ Cancelled
 *
 * The verb keys off the TARGET (unlike partner, which keys off the origin). The
 * forward moves (Approve/Start/Complete) are blocked while paused; Reject and
 * Cancel are not (aborting always passes). `Draft` is creation-only and never a
 * target; the terminals (Completed/Rejected/Cancelled) exit nowhere.
 */
export type ProjectStatusCode =
  | 'Draft'
  | 'Proposal'
  | 'Planned'
  | 'InProgress'
  | 'Completed'
  | 'Rejected'
  | 'Cancelled'

const PROJECT_TRANSITIONS: Record<ProjectStatusCode, ProjectStatusCode[]> = {
  Draft: ['Proposal', 'Cancelled'],
  Proposal: ['Planned', 'Rejected', 'Cancelled'],
  Planned: ['InProgress', 'Cancelled'],
  InProgress: ['Completed', 'Cancelled'],
  Completed: [],
  Rejected: [],
  Cancelled: [],
}

/** Forward progress targets the backend rejects while a project is paused. */
const PAUSE_BLOCKED_TARGETS: readonly ProjectStatusCode[] = ['Planned', 'InProgress', 'Completed']

/**
 * Legal targets from `from`. When `isPaused`, the forward moves the backend would
 * reject are dropped — Reject and Cancel remain, since aborting always passes.
 * An unrecognised status yields none.
 */
export function allowedTransitions(from: string, isPaused = false): ProjectStatusCode[] {
  const targets = PROJECT_TRANSITIONS[from as ProjectStatusCode] ?? []
  return isPaused ? targets.filter((t) => !PAUSE_BLOCKED_TARGETS.includes(t)) : targets
}

/** The verb for a transition, keyed off the target. */
export function transitionLabel(to: ProjectStatusCode): string {
  switch (to) {
    case 'Proposal': return 'Submit'
    case 'Planned': return 'Approve'
    case 'InProgress': return 'Start'
    case 'Completed': return 'Complete'
    case 'Rejected': return 'Reject'
    case 'Cancelled': return 'Cancel'
    default: return ''
  }
}

export interface ProjectTransitionMeta {
  icon: string
  /** PrimeVue severity for the menu-item accent. */
  severity: 'success' | 'warn' | 'danger' | 'secondary'
  /**
   * Whether the move captures a reason, and whether it is mandatory. `required`
   * and `optional` route through the reason Dialog (which doubles as the
   * confirmation); `none` applies directly.
   */
  reason: 'none' | 'optional' | 'required'
  /** Past-tense success message, using the same verb as the label. */
  success: string
}

const PROJECT_TRANSITION_META: Record<ProjectStatusCode, ProjectTransitionMeta> = {
  Proposal: { icon: 'i-lucide-send', severity: 'secondary', reason: 'none', success: 'Project submitted' },
  Planned: { icon: 'i-lucide-circle-check', severity: 'success', reason: 'none', success: 'Project approved' },
  InProgress: { icon: 'i-lucide-play', severity: 'secondary', reason: 'none', success: 'Project started' },
  Completed: { icon: 'i-lucide-flag', severity: 'success', reason: 'none', success: 'Project completed' },
  Rejected: { icon: 'i-lucide-circle-x', severity: 'danger', reason: 'required', success: 'Project rejected' },
  Cancelled: { icon: 'i-lucide-ban', severity: 'danger', reason: 'optional', success: 'Project cancelled' },
  Draft: { icon: '', severity: 'secondary', reason: 'none', success: '' },
}

/** Presentation for a transition, keyed off the target. */
export function transitionMeta(to: ProjectStatusCode): ProjectTransitionMeta {
  return PROJECT_TRANSITION_META[to]
}

/** Statuses in which a project may be paused (the health axis is only live here). */
export const PAUSABLE_STATUSES: readonly ProjectStatusCode[] = ['Proposal', 'Planned', 'InProgress']

export function isPausable(status: string): boolean {
  return PAUSABLE_STATUSES.includes(status as ProjectStatusCode)
}
