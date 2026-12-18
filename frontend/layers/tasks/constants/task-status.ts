/**
 * Tone maps for task status and priority, keyed by the backend enum names
 * (which are also the catalogue item ids for these enum-backed catalogues).
 *
 * Both fall back to `neutral` via their accessors, so a value the backend adds
 * later renders as a plain chip rather than an unstyled or broken cell — the
 * label still comes from the catalogue, so it reads correctly regardless.
 */

/** AppStatusChip tones. */
export type Tone = 'primary' | 'success' | 'warn' | 'danger' | 'info' | 'neutral'

const STATUS_TONES: Record<string, Tone> = {
  Pending: 'neutral',
  InProgress: 'primary',
  Completed: 'success',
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
 * Statuses that are noise in an owner's task roster.
 *
 * These rows are DE-EMPHASISED, never removed. The endpoint's `status` filter
 * takes one positive value and cannot express "everything except cancelled", and
 * excluding them client-side would strip rows from a page the server has already
 * counted — leaving the total and the paginator disagreeing with the screen.
 *
 * `Completed` is DELIBERATELY ABSENT. Muting marks abandoned work; a completed
 * task is finished work, and dimming it would say something untrue. The projects
 * equivalent draws the same line — its muted set is Cancelled + Rejected, both
 * abandonment, with Completed left at full emphasis.
 */
export const MUTED_TASK_STATUSES: readonly string[] = ['Cancelled']

export function isMutedStatus(id?: string | null): boolean {
  return !!id && MUTED_TASK_STATUSES.includes(id)
}

/**
 * The "no restriction" choice offered alongside the status catalogue in an
 * owner's task panel.
 *
 * ITS ID MUST NOT BE EMPTY, and that is the whole reason this is a constant
 * rather than an inline literal. The panel's USelect sits on reka-ui's Select,
 * whose SelectItem refuses an empty-string value — `''` is its "cleared, show
 * the placeholder" value — and throws as soon as the list opens. `null` would
 * render, but USelect's model type has no `null`, so the value has to be a
 * real string. Resting on "All statuses" is a choice the caller made, so it
 * has to carry its label.
 *
 * Declared HERE rather than imported from the projects layer, which has an
 * identical constant: importing a projects constant to label a task filter would
 * couple the two domains over a shared string. What has to be reproduced is the
 * guard against an empty value, not the identifier.
 *
 * The underscores keep it from colliding with a catalogue id — for this
 * enum-backed catalogue, ids are the backend's enum names.
 */
export const ALL_TASK_STATUSES_OPTION = { id: '__all__', name: 'All statuses' } as const

/**
 * Which owner states refuse new tasks — ONE RULE PER OWNER KIND, not a shared
 * list.
 *
 * A single list looked right until the second owner arrived and showed it could
 * not work. The two lifecycles share exactly one closed state, and even that one
 * differs in meaning:
 *
 *   project    Completed · Rejected · Cancelled     + isPaused (separate axis)
 *   campaign   Completed · Archived
 *
 * A campaign's `Completed` is REOPENABLE (`Completed → Active`); a project's is
 * terminal. Applied to a campaign, the project list would have allowed
 * `Archived` — the very state to block — and refused a campaign that can be
 * reopened. `Rejected` and `Cancelled` do not exist in the campaign lifecycle at
 * all.
 *
 * Both are CLIENT-SIDE rules: `POST /api/tasks` checks neither the owner's
 * status nor its pause state. Withholding an action the server would accept is
 * harmless; the disabled control carries a tooltip so it is not silent.
 */

/** Project statuses that take no new tasks. */
const PROJECT_CLOSED_STATUSES: readonly string[] = ['Completed', 'Rejected', 'Cancelled']

/**
 * Whether a project in this status may take new tasks.
 *
 * STATUS ONLY. A paused project also refuses tasks, but pause is a separate
 * boolean on a separate axis — and a project-only one, since campaigns close via
 * `Archived` and contacts via `isActive`. The owning page composes the two
 * (`projectAcceptsTasks(status) && !isPaused`) and owns the wording, because
 * only it can tell a final refusal from a temporary one.
 */
export function projectAcceptsTasks(status?: string | null): boolean {
  return !!status && !PROJECT_CLOSED_STATUSES.includes(status)
}

/**
 * Partner statuses that take no new tasks.
 *
 * Named late. The partner rule first appeared inline on `PartnerDetailTabs`,
 * which already computed it as `writable` for its contacts and projects create
 * triggers — so there was nothing to add. The create DIALOG is the second
 * consumer, and a rule with two callers belongs somewhere both can reach.
 *
 * `writable` on that page stays as it is: it means "this partner takes new
 * records" for its other two triggers, and the two happen to coincide today.
 * They are free to diverge without disturbing each other.
 *
 * NOT the same as `assignableOnly` on `ContactPartnerPicker`, which additionally
 * requires `approvedForNewProjects` — a PROJECT gate. A partner not approved for
 * new projects takes tasks perfectly well.
 */
const PARTNER_CLOSED_STATUSES: readonly string[] = ['Suspended', 'Archived']

/** Whether a partner in this status may take new tasks. */
export function partnerAcceptsTasks(status?: string | null): boolean {
  return !!status && !PARTNER_CLOSED_STATUSES.includes(status)
}

/** Campaign statuses that take no new tasks. */
const CAMPAIGN_CLOSED_STATUSES: readonly string[] = ['Completed', 'Archived']

/**
 * Whether a campaign in this status may take new tasks.
 *
 * Matches the rule the campaign's own Projects tab already applies, so the two
 * tabs on one page cannot disagree about whether the campaign is open for new
 * work. A campaign has no pause axis, so this is the whole rule — one reason,
 * one message, unlike a project.
 */
export function campaignAcceptsTasks(status?: string | null): boolean {
  return !!status && !CAMPAIGN_CLOSED_STATUSES.includes(status)
}

/**
 * The task lifecycle, mirrored on the client.
 *
 * TWO AXES. This table is the PROGRESS axis (status); the HEALTH axis
 * (`isBlocked`) is orthogonal and handled by `TaskBlockActions`. The backend
 * owns the real rules; this table is advisory, so the UI only ever OFFERS legal
 * moves. A rejection means the local status was stale and the caller resyncs.
 *
 *   Pending ──Start──▶ InProgress ──Complete──▶ Completed
 *      │                    │
 *      └──── Cancel ────────┴──────────────────▶ Cancelled
 *
 * The verb keys off the TARGET, as in projects. `Pending` is creation-only and
 * NEVER a target — a task is born there and only leaves. The terminals exit
 * nowhere, and by a backend invariant a terminal task is never blocked.
 */
export type TaskStatusCode = 'Pending' | 'InProgress' | 'Completed' | 'Cancelled'

const TASK_TRANSITIONS: Record<TaskStatusCode, TaskStatusCode[]> = {
  Pending: ['InProgress', 'Cancelled'],
  InProgress: ['Completed', 'Cancelled'],
  Completed: [],
  Cancelled: [],
}

/**
 * Forward moves withheld while a task is blocked. Cancel is absent on purpose —
 * aborting always passes, and cancelling is what clears a block.
 *
 * MATCHES THE BACKEND EXACTLY. Starting AND completing a blocked task are both
 * refused server-side, which the contract now states outright; this list was
 * written while only the second half was confirmed, and withholding the first
 * was the safe guess rather than a known rule. A "blocked" task that still
 * advances would not mean anything.
 */
const BLOCK_BLOCKED_TARGETS: readonly TaskStatusCode[] = ['InProgress', 'Completed']

/**
 * Legal targets from `from`. When `isBlocked`, the forward moves are dropped and
 * only Cancel remains. An unrecognised status yields none.
 */
export function allowedTransitions(from: string, isBlocked = false): TaskStatusCode[] {
  const targets = TASK_TRANSITIONS[from as TaskStatusCode] ?? []
  return isBlocked ? targets.filter((t) => !BLOCK_BLOCKED_TARGETS.includes(t)) : targets
}

/** The verb for a transition, keyed off the target. */
export function transitionLabel(to: TaskStatusCode): string {
  switch (to) {
    case 'InProgress': return 'Start'
    case 'Completed': return 'Complete'
    case 'Cancelled': return 'Cancel'
    default: return ''
  }
}

export interface TaskTransitionMeta {
  icon: string
  /** PrimeVue severity for the menu-item accent. */
  severity: 'success' | 'warn' | 'danger' | 'secondary'
  /**
   * Whether the move captures a reason, and whether it is mandatory. `optional`
   * routes through the reason Popover (which doubles as the confirmation);
   * `none` applies directly. Only cancellation records a reason server-side.
   */
  reason: 'none' | 'optional' | 'required'
  /** Past-tense success message, using the same verb as the label. */
  success: string
}

const TASK_TRANSITION_META: Record<TaskStatusCode, TaskTransitionMeta> = {
  InProgress: { icon: 'i-lucide-play', severity: 'secondary', reason: 'none', success: 'Task started' },
  Completed: { icon: 'i-lucide-circle-check', severity: 'success', reason: 'none', success: 'Task completed' },
  Cancelled: { icon: 'i-lucide-ban', severity: 'danger', reason: 'optional', success: 'Task cancelled' },
  Pending: { icon: '', severity: 'secondary', reason: 'none', success: '' },
}

/** Presentation for a transition, keyed off the target. */
export function transitionMeta(to: TaskStatusCode): TaskTransitionMeta {
  return TASK_TRANSITION_META[to]
}

/**
 * Statuses in which a task may be blocked — the health axis is only live here.
 * Outside them the backend refuses the block outright, so the control does not
 * render rather than offering a move that errors.
 */
export const BLOCKABLE_STATUSES: readonly TaskStatusCode[] = ['Pending', 'InProgress']

export function isBlockable(status: string): boolean {
  return BLOCKABLE_STATUSES.includes(status as TaskStatusCode)
}
