/**
 * The campaign lifecycle state machine, mirrored on the client.
 *
 * The backend owns the real rules and rejects anything illegal with a 500
 * carrying the rule text (not the 400 you would expect — a result-mapping gap
 * the contract documents); this
 * table exists so the UI only ever OFFERS legal moves. Advisory, never a
 * correctness boundary — a rejection means the local status was stale and the
 * caller resyncs from the server.
 *
 *   Draft ──Plan──▶ Planned ──┐
 *     │                       ├─Activate─▶ Active ──Complete─▶ Completed
 *     └────────Activate───────┘             │  ▲                  │
 *                                    Archive │  └──Reopen──────────┘
 *                                            ▼        Active
 *                                        Archived ──Restore──▶ Active
 *
 * You always send the DESTINATION status; the server resolves the operation
 * (`Active` → Activate / Reopen / Restore by current state). `Draft` is never a
 * target — the API rejects it.
 */

/** The five campaign statuses (SmartEnum names). */
export type CampaignStatusCode = 'Draft' | 'Planned' | 'Active' | 'Completed' | 'Archived'

/** AppStatusChip / AppStatCard tones. */
export type Tone = 'primary' | 'success' | 'warn' | 'danger' | 'info' | 'neutral'

export interface StatusPresentation {
  icon: string
  tone: Tone
}

/**
 * How a status LOOKS, keyed by the backend enum name (also the catalogue item
 * id, these being enum-backed).
 *
 * One registry so the table's chip and the stats tile can never drift apart —
 * they used to be a tone map in the page and a hardcoded icon in a literal
 * array, which is precisely how a status ends up green in one place and grey in
 * the other.
 */
const STATUS_PRESENTATION: Record<CampaignStatusCode, StatusPresentation> = {
  Draft: { icon: 'i-lucide-file-pen', tone: 'neutral' },
  Planned: { icon: 'i-lucide-calendar', tone: 'info' },
  Active: { icon: 'i-lucide-zap', tone: 'success' },
  Completed: { icon: 'i-lucide-circle-check', tone: 'primary' },
  Archived: { icon: 'i-lucide-inbox', tone: 'neutral' },
}

/**
 * What an UNRECOGNISED status renders as. Exported because the statistics strip
 * must render a bucket the client has never heard of rather than dropping it —
 * a missing tile would understate a total the same response prints beside it.
 */
export const FALLBACK_STATUS_PRESENTATION: StatusPresentation = {
  icon: 'i-lucide-circle',
  tone: 'neutral',
}

export function statusPresentation(id?: string | null): StatusPresentation {
  return (id && STATUS_PRESENTATION[id as CampaignStatusCode]) || FALLBACK_STATUS_PRESENTATION
}

/** Tone alone, for callers that only style a chip. */
export function statusTone(id?: string | null): Tone {
  return statusPresentation(id).tone
}

export const CAMPAIGN_TRANSITIONS: Record<CampaignStatusCode, CampaignStatusCode[]> = {
  Draft: ['Planned', 'Active', 'Archived'],
  Planned: ['Active', 'Archived'],
  Active: ['Completed', 'Archived'],
  Completed: ['Active', 'Archived'],
  Archived: ['Active'],
}

/** Legal targets from `from`. An unrecognised status yields none. */
export function allowedTransitions(from: string): CampaignStatusCode[] {
  return CAMPAIGN_TRANSITIONS[from as CampaignStatusCode] ?? []
}

/**
 * The verb for a transition. `→ Active` depends on the ORIGIN: Reopen from
 * Completed, Restore from Archived, Activate otherwise.
 */
export function transitionLabel(from: string, to: CampaignStatusCode): string {
  if (to === 'Active') {
    if (from === 'Completed') return 'Reopen'
    if (from === 'Archived') return 'Restore'
    return 'Activate'
  }
  if (to === 'Planned') return 'Plan'
  if (to === 'Completed') return 'Complete'
  return 'Archive'
}

/** Confirmation copy for a transition that takes capability away. */
export interface TransitionConfirm {
  header: (campaignName: string) => string
  message: string
}

export interface TransitionMeta {
  icon: string
  /** PrimeVue severity for the menu item accent. */
  severity: 'success' | 'warn' | 'danger' | 'secondary'
  /** Confirmation copy, or `null` to apply directly. Only Archive confirms. */
  confirm: TransitionConfirm | null
  /** Past-tense success message. */
  success: string
  /** What the move does, in one line — the phone's status sheet prints it under the verb. */
  hint: string
}

const PLAN: TransitionMeta = {
  icon: 'i-lucide-calendar',
  severity: 'secondary',
  confirm: null,
  success: 'Campaign planned',
  hint: 'Dates and projects are set; not running yet',
}
const ACTIVATE: TransitionMeta = {
  icon: 'i-lucide-zap',
  severity: 'success',
  confirm: null,
  success: 'Campaign activated',
  hint: 'Starts the campaign now',
}
const REOPEN: TransitionMeta = {
  icon: 'i-lucide-rotate-ccw',
  severity: 'secondary',
  confirm: null,
  success: 'Campaign reopened',
  hint: 'Runs the campaign again',
}
const RESTORE: TransitionMeta = {
  icon: 'i-lucide-rotate-ccw',
  severity: 'secondary',
  confirm: null,
  success: 'Campaign restored',
  hint: 'Brings it back to the list, running',
}
const COMPLETE: TransitionMeta = {
  icon: 'i-lucide-circle-check',
  severity: 'success',
  confirm: null,
  success: 'Campaign completed',
  hint: 'Closes the run. You can reopen it later.',
}
const ARCHIVE: TransitionMeta = {
  icon: 'i-lucide-inbox',
  severity: 'danger',
  confirm: {
    header: (name) => `Archive ${name}?`,
    message:
      'Archived campaigns are removed from active listings. You can restore this campaign later.',
  },
  success: 'Campaign archived',
  hint: 'Hides it from the list. You can restore it later.',
}

/** Presentation for a transition, keyed off the origin like the label. */
export function transitionMeta(from: string, to: CampaignStatusCode): TransitionMeta {
  if (to === 'Active') {
    if (from === 'Completed') return REOPEN
    if (from === 'Archived') return RESTORE
    return ACTIVATE
  }
  if (to === 'Planned') return PLAN
  if (to === 'Completed') return COMPLETE
  return ARCHIVE
}
