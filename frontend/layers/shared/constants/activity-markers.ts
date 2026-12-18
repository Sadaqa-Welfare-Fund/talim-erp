/**
 * Visual markers for recorded activity, shared by every surface that renders it.
 *
 * Only the icon and tone are mapped — the LABEL is derived from the action
 * identifier itself (`useAppFormatters().humanize`), so this table never needs
 * an entry just to make an action readable. An action the backend introduces
 * later renders as words with the neutral marker on day one; giving it a proper
 * icon is then a one-line improvement rather than a bug fix.
 *
 * MOVED HERE FROM `layers/partners/constants/partner-activity.ts`, where it
 * lived while it was one module's table and stayed while four other layers
 * imported it — the old file's own comment admitted the arrangement. The
 * interaction feed is the sixth consumer and the first outside a record panel,
 * which is the point at which "partners happens to own it" stops being
 * defensible: a table a new layer must reach into the partners layer for is not
 * the partners layer's.
 *
 * TWO CONSUMERS WITH DIFFERENT NEEDS, and both are served from here:
 *
 *   The five AUDIT PANELS render `tone`. Each sits on a surface that is entirely
 *   one module, so the module carries no information there and the marker is
 *   free to say what KIND of act happened — a revocation in red, an approval in
 *   green.
 *
 *   The INTERACTION FEED renders the module's colour instead and keeps only the
 *   `icon`. It mixes every module in one stream, so which module was touched is
 *   the most useful thing a colour can say there, and the tone would duplicate
 *   the label sitting beside it.
 *
 * Hence `activityMarker` returns both and neither caller is obliged to use both.
 */

export type ActivityTone = 'primary' | 'success' | 'warn' | 'danger' | 'neutral'

export interface ActivityMarker {
  icon: string
  tone: ActivityTone
}

const NEUTRAL: ActivityMarker = { icon: 'i-tabler-circle-filled', tone: 'neutral' }

const MARKERS: Record<string, ActivityMarker> = {
  Created: { icon: 'i-lucide-circle-plus', tone: 'primary' },
  Activated: { icon: 'i-lucide-circle-check', tone: 'success' },
  Restored: { icon: 'i-lucide-rotate-ccw', tone: 'success' },
  Suspended: { icon: 'i-lucide-circle-pause', tone: 'warn' },
  Archived: { icon: 'i-lucide-inbox', tone: 'neutral' },
  Approved: { icon: 'i-lucide-badge-check', tone: 'success' },
  ApprovalRevoked: { icon: 'i-lucide-ban', tone: 'danger' },
  // Task lifecycle. Added here rather than forked into a task-local map: this
  // table is already imported cross-layer by projects, campaigns and contacts,
  // and `Created` above is shared by all of them. Without these five, a task's
  // trail would be a run of neutral dots — readable, thanks to the derived
  // label, but carrying no signal.
  InProgress: { icon: 'i-lucide-play', tone: 'primary' },
  Completed: { icon: 'i-lucide-circle-check', tone: 'success' },
  Cancelled: { icon: 'i-lucide-circle-x', tone: 'danger' },
  Blocked: { icon: 'i-lucide-ban', tone: 'warn' },
  Unblocked: { icon: 'i-lucide-lock-open', tone: 'success' },
  // Edits and the acts the global feed surfaced. The five panels showed these as
  // neutral dots and nobody minded, because a panel about one partner is already
  // a page about editing that partner. In a feed mixing every module, an edit is
  // the single most common entry and a run of identical dots is most of the
  // screen.
  ProfileUpdated: { icon: 'i-lucide-pencil', tone: 'primary' },
  ComplianceUpdated: { icon: 'i-lucide-shield', tone: 'primary' },
  Updated: { icon: 'i-lucide-pencil', tone: 'primary' },
  MouSigned: { icon: 'i-lucide-file-pen', tone: 'success' },
  DueDiligenceChanged: { icon: 'i-lucide-shield', tone: 'warn' },
  PrimaryContactChanged: { icon: 'i-lucide-user-pen', tone: 'primary' },
  ManagerAssigned: { icon: 'i-lucide-user-plus', tone: 'primary' },
  Reassigned: { icon: 'i-lucide-refresh-cw', tone: 'primary' },
  LinkedToPartner: { icon: 'i-lucide-link', tone: 'primary' },
  UnlinkedFromPartner: { icon: 'i-lucide-x', tone: 'warn' },
  Deactivated: { icon: 'i-lucide-circle-pause', tone: 'warn' },
  Planned: { icon: 'i-lucide-calendar', tone: 'primary' },
  Proposal: { icon: 'i-lucide-send', tone: 'primary' },
  Rejected: { icon: 'i-lucide-circle-x', tone: 'danger' },
  Reopened: { icon: 'i-lucide-rotate-ccw', tone: 'primary' },
  Paused: { icon: 'i-lucide-pause', tone: 'warn' },
  Resumed: { icon: 'i-lucide-play', tone: 'success' },
  AssessmentRatingRecorded: { icon: 'i-lucide-star', tone: 'primary' },
  AssessmentRatingRetracted: { icon: 'i-tabler-star-filled', tone: 'warn' },
}

/** The marker for an action, falling back to a neutral dot for anything unmapped. */
export function activityMarker(action: string): ActivityMarker {
  return MARKERS[action] ?? NEUTRAL
}

/** Tailwind classes for the marker badge, keyed by tone. */
export const ACTIVITY_TONE_CLASSES: Record<ActivityTone, string> = {
  primary: 'bg-primary-50 text-primary-600 dark:bg-primary-950/40 dark:text-primary-400',
  success: 'bg-green-50 text-green-600 dark:bg-green-950/30 dark:text-green-400',
  warn: 'bg-amber-50 text-amber-600 dark:bg-amber-950/30 dark:text-amber-400',
  danger: 'bg-rose-50 text-rose-600 dark:bg-rose-950/30 dark:text-rose-400',
  neutral: 'bg-surface-100 text-surface-500 dark:bg-surface-800 dark:text-surface-400',
}
