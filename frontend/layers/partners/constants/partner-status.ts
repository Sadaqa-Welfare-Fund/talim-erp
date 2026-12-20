/**
 * The partner lifecycle state machine, mirrored on the client.
 *
 * The backend owns the real rules and rejects anything illegal with a 400; this
 * table exists so the UI only ever OFFERS legal moves. It is advisory, never a
 * correctness boundary — a rejection means the local status was stale, and the
 * caller resyncs from the server.
 *
 *         ┌───────┐
 *         │ Draft │ ──Activate──▶ ┌────────┐ ──Suspend──▶ ┌───────────┐
 *         └───┬───┘               │ Active │ ◀──Activate──│ Suspended │
 *             │                   └───┬────┘              └─────┬─────┘
 *             │ Archive               │ Archive                 │ Archive
 *             └────────────────┐      │      ┌──────────────────┘
 *                              ▼      ▼      ▼
 *                           ┌──────────────────┐
 *                           │     Archived     │ ──Restore──▶ Active
 *                           └──────────────────┘
 *
 * `Draft` is creation-only and is never a target. `Archived` is semi-terminal:
 * it exits only to `Active`.
 */

import type { PartnerDetail, PartnerStatusCode } from '../types/partner'

/** AppStatusChip / AppStatCard tones. */
export type Tone = 'primary' | 'success' | 'warn' | 'danger' | 'info' | 'neutral'

/**
 * Status and risk tones, keyed by the backend enum name (also the catalogue item
 * id, these being enum-backed).
 *
 * One home for both so the table's chips, the detail header's chips and the list
 * page's risk tiles cannot disagree about what "Suspended" or "Critical" looks
 * like — they were previously two hand-copied maps in two files, which is how
 * that disagreement starts.
 */
const STATUS_TONES: Record<string, Tone> = {
  Draft: 'neutral',
  Active: 'success',
  Suspended: 'warn',
  Archived: 'neutral',
}

const RISK_TONES: Record<string, Tone> = {
  // Not a degree of risk — an absence of assessment. Deliberately colourless, so
  // it cannot be misread as a mild version of Low. Listed rather than left to the
  // `neutral` fallback below: this one is a decision, not a default.
  Unassessed: 'neutral',
  Low: 'success',
  Medium: 'warn',
  High: 'danger',
  Critical: 'danger',
}

/** Both fall back to `neutral`, so a member added server-side still renders. */
export function statusTone(id?: string | null): Tone {
  return (id && STATUS_TONES[id]) || 'neutral'
}

export function riskTone(id?: string | null): Tone {
  return (id && RISK_TONES[id]) || 'neutral'
}

/** The tones a 1–5 score can take. A subset of `Tone`, so the maps stay total. */
export type ScoreTone = 'danger' | 'warn' | 'success' | 'neutral'

/**
 * Where a score sits on the 1–5 scale, as a tone.
 *
 * THE BANDS ARE THE INTEGERS THE FIGURE ROUNDS TO, and that is the whole reason
 * this function exists rather than two hand-written tables. A single rating is
 * an integer; a criterion average and the overall figure are continuous. Rounding
 * makes them agree by construction: a rating of 3 and an average of exactly 3.00
 * are both `warn`, and 3.83 rounds to 4 and reads as `success` exactly as a bare
 * 4 does. Two independent threshold tables would eventually disagree about 3.5.
 *
 *   rounds to 1 or 2   danger
 *   rounds to 3        warn
 *   rounds to 4 or 5   success
 *   null               neutral
 *
 * `null` IS NOT A LOW SCORE. An unassessed partner has not scored badly; it has
 * not been assessed, and colouring it red would publish a judgement nobody made.
 */
export function scoreTone(score?: number | null): ScoreTone {
  if (score == null) return 'neutral'
  const band = Math.round(score)
  if (band <= 2) return 'danger'
  if (band === 3) return 'warn'
  return 'success'
}

/**
 * The figure's own colour, for a score set as TYPE rather than as a chip.
 *
 * Text only — no fill. A score is read as a number first and a judgement second,
 * so the numerals carry the tone and nothing boxes them in.
 */
export const SCORE_TEXT: Record<ScoreTone, string> = {
  danger: 'text-red-600 dark:text-red-400',
  warn: 'text-amber-600 dark:text-amber-400',
  success: 'text-emerald-600 dark:text-emerald-400',
  neutral: 'text-surface-900 dark:text-surface-50',
}

/**
 * The same bands as a filled marker, for a score standing alone with no label
 * beside it — the history rows, where the numeral IS the row's leading element.
 */
export const SCORE_MARKER: Record<ScoreTone, string> = {
  danger: 'bg-red-500/10 text-red-600 dark:text-red-400',
  warn: 'bg-amber-500/10 text-amber-600 dark:text-amber-400',
  success: 'bg-emerald-500/10 text-emerald-600 dark:text-emerald-400',
  neutral: 'bg-surface-100 text-surface-500 dark:bg-surface-700 dark:text-surface-400',
}

export const PARTNER_TRANSITIONS: Record<PartnerStatusCode, PartnerStatusCode[]> = {
  Draft: ['Active', 'Archived'],
  Active: ['Suspended', 'Archived'],
  Suspended: ['Active', 'Archived'],
  Archived: ['Active'],
}

/** Legal targets from `from`. An unrecognised status yields none. */
export function allowedTransitions(from: PartnerStatusCode): PartnerStatusCode[] {
  return PARTNER_TRANSITIONS[from] ?? []
}

/**
 * The verb for a transition. It depends on the ORIGIN, not just the target:
 * `→ Active` is "Activate" from Draft/Suspended but "Restore" from Archived,
 * because the user is undoing rather than promoting.
 */
export function transitionLabel(from: PartnerStatusCode, to: PartnerStatusCode): string {
  if (to === 'Active') return from === 'Archived' ? 'Restore' : 'Activate'
  if (to === 'Suspended') return 'Suspend'
  if (to === 'Archived') return 'Archive'
  return ''
}

/** Confirmation copy for a transition that takes capability away. */
export interface TransitionConfirm {
  /** Question naming the partner, e.g. `Archive Bangladesh Foundation?` */
  header: (partnerName: string) => string
  /** The consequence, and the fact that it can be undone. */
  message: string
}

export interface TransitionMeta {
  icon: string
  /** PrimeVue severity for the menu item accent. */
  severity: 'success' | 'warn' | 'danger' | 'secondary'
  /**
   * Copy for the confirmation step, or `null` to apply directly. Only the
   * transitions that RESTRICT what a partner can do confirm — confirming
   * everything trains users to dismiss dialogs.
   */
  confirm: TransitionConfirm | null
  /** Past-tense success message, using the same verb as the label. */
  success: string
}

const ACTIVATE: TransitionMeta = {
  icon: 'i-lucide-circle-check',
  severity: 'success',
  confirm: null,
  success: 'Partner activated',
}

const RESTORE: TransitionMeta = {
  icon: 'i-lucide-rotate-ccw',
  severity: 'secondary',
  confirm: null,
  success: 'Partner restored',
}

const SUSPEND: TransitionMeta = {
  icon: 'i-lucide-circle-pause',
  severity: 'warn',
  confirm: {
    header: (name) => `Suspend ${name}?`,
    message:
      'Suspended partners cannot receive new projects until they are activated again. You can activate this partner later.',
  },
  success: 'Partner suspended',
}

const ARCHIVE: TransitionMeta = {
  icon: 'i-lucide-inbox',
  severity: 'danger',
  confirm: {
    header: (name) => `Archive ${name}?`,
    message:
      'Archived partners are removed from active listings and cannot receive new projects. You can restore this partner later.',
  },
  success: 'Partner archived',
}

/**
 * Presentation for a transition. Like the label, it keys off the origin so that
 * `Archived → Active` reads as a restore rather than an activation.
 */
export function transitionMeta(from: PartnerStatusCode, to: PartnerStatusCode): TransitionMeta {
  if (to === 'Active') return from === 'Archived' ? RESTORE : ACTIVATE
  if (to === 'Suspended') return SUSPEND
  return ARCHIVE
}

/**
 * Whether the partner may be put on a new project: Active AND approved for new
 * projects. Two independent axes, either one enough to bar it. The backend holds
 * the same rule (`Partner.AssignableToNewProjects`); this is the one place the
 * client states it, for the header, the Projects tab and the Overview.
 */
export function isUsableForNewProjects(
  p: Pick<PartnerDetail, 'status' | 'approvedForNewProjects'>,
): boolean {
  return p.status?.id === 'Active' && p.approvedForNewProjects
}

/**
 * An active partner approved for new projects is ready to be paid — and has
 * nowhere to pay into. One predicate, because two surfaces answer it: the Bank
 * Accounts tab badge and the alert inside that tab. Quiet before activation or
 * approval, when no payment can happen anyway.
 */
export function needsBankAccount(
  p: Pick<PartnerDetail, 'status' | 'approvedForNewProjects' | 'bankAccounts'>,
): boolean {
  return p.status?.id === 'Active' && p.approvedForNewProjects && !p.bankAccounts?.length
}
