/**
 * Partner onboarding — the four steps between a prospect and a working partner,
 * read off the `PartnerDetail` the page already holds.
 *
 * NO ACTIVE STEP. Approving a Draft partner for projects activates it in the
 * same act (`PartnerApprovalActions`): someone who approves a partner for work
 * wants it in use, so activation is not a step anyone takes on its own.
 *
 * EACH STEP IS JUDGED ON ITS OWN PREDICATE. The backend enforces no order
 * between them: a partner can be approved before its MoU is signed, or activated
 * with due diligence still open. Inferring "done" from position would claim
 * steps the record says are not done, so a later step may show as done while an
 * earlier one is still open. The CURRENT step is simply the first one not done.
 *
 * LABELS: done → "Done", the current step → "Now", the rest → "Pending". Due
 * diligence is the exception: a status that is neither done nor not-started
 * ("In Progress", "Rejected") keeps its own name and tone, so a rejection never
 * reads as a plain "Now".
 *
 * NO DATA IS INVENTED. Provenance (who, when) is shown only where the wire
 * carries it; a part nobody recorded drops out of the meta line. Partners
 * decided before due diligence was stamped show the status alone.
 *
 * PURE: `formatDate` is passed in, so this stays testable without Nuxt.
 */
import type { PartnerDetail } from '~~/layers/partners/types/partner'
import { isUsableForNewProjects } from '~~/layers/partners/constants/partner-status'

export type OnboardingStepKey = 'profile' | 'dueDiligence' | 'mou' | 'approval'
export type OnboardingStepState = 'done' | 'current' | 'upcoming'
export type OnboardingTone = 'success' | 'warn' | 'danger' | 'neutral'

export interface OnboardingStep {
  key: OnboardingStepKey
  n: number
  title: string
  /** One sentence: what the step is. Not drawn by the rail card (one meta line per step, per canvas). */
  description: string
  state: OnboardingStepState
  statusLabel: string
  tone: OnboardingTone
  /** One line: "Signed · 08 Nov 2026 · Maria Santos", the vetting hint on an undecided due diligence, or null. */
  meta: string | null
}

export interface Onboarding {
  steps: OnboardingStep[]
  doneCount: number
  total: number
  /** The first step not done, or null once onboarding is complete. */
  current: OnboardingStep | null
  complete: boolean
  usable: boolean
  /** Suspended or Archived: the status speaks for the partner, not onboarding. */
  dormant: boolean
}

/** What the step predicates read — all a list row carries. */
type StepSource = Pick<PartnerDetail, 'status' | 'dueDiligenceStatus' | 'mouSigned' | 'approvedForNewProjects'>

type Source = Pick<
  PartnerDetail,
  | 'status'
  | 'dueDiligenceStatus'
  | 'mouSigned'
  | 'mouSignedOnUtc'
  | 'mouSignedBy'
  | 'approvedForNewProjects'
  | 'approvedOnUtc'
  | 'approvedBy'
  | 'createdOnUtc'
  | 'createdBy'
  | 'dueDiligenceChangedOnUtc'
  | 'dueDiligenceChangedBy'
>

interface StepDef {
  key: OnboardingStepKey
  title: string
  description: string
  done: (p: StepSource) => boolean
}

export const ONBOARDING_STEPS: readonly StepDef[] = [
  {
    key: 'profile',
    title: 'Profile',
    description: 'Basic record of the organisation',
    done: () => true,
  },
  {
    key: 'dueDiligence',
    title: 'Due diligence',
    description: 'Vetting of the organisation’s legitimacy, governance and finances before any commitment.',
    done: (p) => p.dueDiligenceStatus?.id === 'Approved',
  },
  {
    key: 'mou',
    title: 'MoU signed',
    description:
      'The signed memorandum of understanding that formalises the partnership. Attach the signed copy in the Documents tab before marking it signed.',
    done: (p) => p.mouSigned,
  },
  {
    key: 'approval',
    title: 'Approved for projects',
    description: 'Decision that this partner may be picked for new projects. Approving a Draft partner also makes it Active.',
    done: (p) => p.approvedForNewProjects,
  },
]

const DORMANT = new Set(['Suspended', 'Archived'])

/** The backend can send an unset `0001-01-01`; year <= 1 means no date. */
function validDate(iso: string | null | undefined): iso is string {
  return !!iso && new Date(iso).getFullYear() > 1
}

function joinMeta(...parts: (string | null | undefined)[]): string {
  return parts.filter(Boolean).join(' · ')
}

const VETTING = 'Vetting legitimacy, governance and finances'

function metaFor(key: OnboardingStepKey, p: Source, fmt: (iso: string) => string, done: boolean): string | null {
  switch (key) {
    case 'profile':
      return validDate(p.createdOnUtc) ? joinMeta('Created', fmt(p.createdOnUtc), p.createdBy?.name) : null
    case 'dueDiligence': {
      const status = p.dueDiligenceStatus
      // Undecided: what the step is for, rather than an empty "Not Started".
      if (!done && (!status || status.id === 'NotStarted')) return VETTING
      const on = p.dueDiligenceChangedOnUtc
      return joinMeta(status?.name, validDate(on) ? fmt(on) : null, p.dueDiligenceChangedBy?.name) || null
    }
    case 'mou':
      return joinMeta('Signed', validDate(p.mouSignedOnUtc) ? fmt(p.mouSignedOnUtc) : null, p.mouSignedBy?.name)
    case 'approval':
      return joinMeta('Approved', validDate(p.approvedOnUtc) ? fmt(p.approvedOnUtc) : null, p.approvedBy?.name)
  }
}

function openStatus(key: OnboardingStepKey, p: Source, isCurrent: boolean): { label: string, tone: OnboardingTone } {
  if (key === 'dueDiligence') {
    const status = p.dueDiligenceStatus
    if (status?.id === 'Rejected') return { label: status.name, tone: 'danger' }
    // Any other status that is not a clean not-started keeps its name.
    if (status && status.id !== 'NotStarted') return { label: status.name, tone: 'warn' }
  }
  return isCurrent ? { label: 'Now', tone: 'warn' } : { label: 'Pending', tone: 'neutral' }
}

export function deriveOnboarding(p: Source, formatDate: (iso: string) => string): Onboarding {
  const doneFlags = ONBOARDING_STEPS.map((d) => d.done(p))
  const currentIndex = doneFlags.indexOf(false)

  const steps = ONBOARDING_STEPS.map<OnboardingStep>((d, i) => {
    const done = doneFlags[i]!
    const isCurrent = i === currentIndex
    const status = done ? { label: 'Done', tone: 'success' as const } : openStatus(d.key, p, isCurrent)
    return {
      key: d.key,
      n: i + 1,
      title: d.title,
      description: d.description,
      state: done ? 'done' : isCurrent ? 'current' : 'upcoming',
      statusLabel: status.label,
      tone: status.tone,
      meta: done || d.key === 'dueDiligence' ? metaFor(d.key, p, formatDate, done) : null,
    }
  })

  const doneCount = doneFlags.filter(Boolean).length
  return {
    steps,
    doneCount,
    total: steps.length,
    current: currentIndex === -1 ? null : steps[currentIndex]!,
    complete: currentIndex === -1,
    usable: isUsableForNewProjects(p),
    dormant: DORMANT.has(p.status?.id),
  }
}

// ── Journey: the row-sized reading ──────────────────────────────────────────

export type JourneyState = 'progress' | 'complete' | 'blocked' | 'suspended' | 'archived'

export interface JourneyNode {
  key: OnboardingStepKey
  title: string
  state: OnboardingStepState
}

/**
 * The onboarding squeezed into a list row: one node per step and a caption.
 *
 * THE CAPTION NAMES WHAT THE PARTNER WAITS ON, never the last step closed. A
 * Suspended or Archived status speaks for the partner instead, ahead of a
 * rejected due diligence — the partner has left the journey either way. A
 * rejected due diligence blocks the journey: it is the one open step that will
 * not close by waiting.
 *
 * Same predicates as `deriveOnboarding`, so the row and the detail page agree.
 */
export interface Journey {
  nodes: JourneyNode[]
  doneCount: number
  total: number
  state: JourneyState
  caption: string
}

export function deriveJourney(p: StepSource): Journey {
  const doneFlags = ONBOARDING_STEPS.map((d) => d.done(p))
  const currentIndex = doneFlags.indexOf(false)

  const nodes = ONBOARDING_STEPS.map<JourneyNode>((d, i) => ({
    key: d.key,
    title: d.title,
    state: doneFlags[i] ? 'done' : i === currentIndex ? 'current' : 'upcoming',
  }))

  const statusId = p.status?.id
  let state: JourneyState
  let caption: string
  if (statusId === 'Suspended' || statusId === 'Archived') {
    state = statusId === 'Suspended' ? 'suspended' : 'archived'
    caption = p.status.name
  }
  else if (currentIndex === -1) {
    state = 'complete'
    caption = 'Active'
  }
  else if (p.dueDiligenceStatus?.id === 'Rejected') {
    state = 'blocked'
    caption = 'Due diligence rejected'
  }
  else {
    state = 'progress'
    caption = nodes[currentIndex]!.title
  }

  return { nodes, doneCount: doneFlags.filter(Boolean).length, total: nodes.length, state, caption }
}

// ── Status strip: the rail's one-line answer to "can I use this partner?" ────

export type StatusStripTone = 'success' | 'warn' | 'neutral'

export interface StatusStrip {
  tone: StatusStripTone
  icon: string
  title: string
  /** The next step and what it costs; null when the title says it all. */
  sub: string | null
}

/**
 * The strip heading the partner rail — the old page-wide status banner and the
 * onboarding strip under it, folded into one slot.
 *
 * A Suspended or Archived status speaks for the partner (today's banner text and
 * tone): onboarding progress is beside the point while dormant. Otherwise the
 * count and next step come from `deriveOnboarding`, so the strip and the
 * onboarding block never disagree.
 *
 * "Potential partner" only while it CANNOT be used. Status and approval are the
 * usability gate and the backend orders none of the steps, so an Active,
 * approved partner can still have due diligence open — a partner with unfinished
 * onboarding, not a prospect.
 */
export function deriveStatusStrip(p: Source): StatusStrip {
  switch (p.status?.id) {
    case 'Suspended':
      return { tone: 'warn', icon: 'i-lucide-circle-pause', title: 'This partner is suspended, paused until reactivated', sub: null }
    case 'Archived':
      return { tone: 'neutral', icon: 'i-lucide-inbox', title: 'This partner is archived', sub: null }
  }

  // Dates are not read here; the identity formatter keeps this pure.
  const o = deriveOnboarding(p, (iso) => iso)
  if (o.complete) {
    return { tone: 'success', icon: 'i-lucide-badge-check', title: 'Active partner', sub: null }
  }
  const lead = o.usable ? 'Onboarding incomplete' : 'Potential partner'
  return {
    tone: 'warn',
    icon: 'i-lucide-route',
    title: `${lead} — ${o.doneCount} of ${o.total} steps complete`,
    sub: `Next: ${o.current?.title} · ${o.usable ? 'Usable in new projects' : 'Can’t be used in new projects yet'}`,
  }
}
