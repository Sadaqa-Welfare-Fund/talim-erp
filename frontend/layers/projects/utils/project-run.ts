import type { Project } from '../types/project'

/**
 * Where a project stands inside its own window, read from the list row alone —
 * the campaign run (`campaignRun`) adapted to what a project carries.
 *
 * DELAYED AND PAUSED ARE THE ROW'S FLAGS, never recounted here. `isDelayed` is
 * computed on the SERVER'S clock (end passed, not terminal, not paused); a
 * second definition in the client would disagree on the first edge case.
 *
 * A project may have NO END DATE (ongoing: never late) or NO DATES AT ALL.
 *
 * - `running`  InProgress inside its window: days left, bar filled by the share elapsed.
 * - `ongoing`  InProgress with no end date: full, quiet bar.
 * - `upcoming` start still ahead: days until it starts.
 * - `overdue`  the act-on-me state: flagged Delayed, or not started past its start date.
 * - `paused`   the pause flag: the bar stopped where today sits.
 * - `ended`    Completed: the end date, bar full.
 * - `closed`   Rejected / Cancelled: not delivered.
 * - `undated`  no start date yet: nothing to say.
 */
export type ProjectRunTone = 'running' | 'ongoing' | 'upcoming' | 'overdue' | 'paused' | 'ended' | 'closed' | 'undated'

export interface ProjectRun {
  tone: ProjectRunTone
  label: string
  /** Bar fill, 0–100. */
  fill: number
}

export type ProjectRunInput = Pick<Project, 'status' | 'startDate' | 'endDate' | 'isPaused' | 'isDelayed'>

const DAY = 86_400_000
const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

/** A wire date (`YYYY-MM-DD`, time part ignored) as a UTC day stamp. */
function day(iso: string): number {
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number)
  return Date.UTC(y!, m! - 1, d!)
}

/** TODAY in the reader's own calendar, never converted through UTC. */
function localDay(d: Date): number {
  return Date.UTC(d.getFullYear(), d.getMonth(), d.getDate())
}

const days = (n: number) => `${n} ${n === 1 ? 'day' : 'days'}`

function short(stamp: number, withYear: boolean): string {
  const d = new Date(stamp)
  return `${d.getUTCDate()} ${MONTHS[d.getUTCMonth()]}${withYear ? ` ${d.getUTCFullYear()}` : ''}`
}

/** Share of the window elapsed by today, first and last day both counted. */
function elapsedShare(start: number, end: number, today: number): number {
  const total = Math.round((end - start) / DAY) + 1
  const elapsed = Math.round((today - start) / DAY) + 1
  return Math.min(100, Math.max(0, Math.round((elapsed / total) * 100)))
}

export function projectRun(p: ProjectRunInput, now: Date = new Date()): ProjectRun {
  if (!p.startDate) return { tone: 'undated', label: '', fill: 0 }

  const today = localDay(now)
  const start = day(p.startDate)
  const end = p.endDate ? day(p.endDate) : null
  const status = p.status?.id

  if (status === 'Rejected' || status === 'Cancelled') {
    return { tone: 'closed', label: 'Not delivered', fill: 0 }
  }

  if (status === 'Completed') {
    if (end == null) return { tone: 'ended', label: 'Ended', fill: 100 }
    const otherYear = new Date(end).getUTCFullYear() !== new Date(today).getUTCFullYear()
    return { tone: 'ended', label: `Ended ${short(end, otherYear)}`, fill: 100 }
  }

  // A pause freezes the clock, so it wins over Delayed (the server agrees: a
  // paused project is never counted delayed).
  if (p.isPaused) {
    return { tone: 'paused', label: 'Paused', fill: end == null ? 100 : elapsedShare(start, end, today) }
  }

  if (p.isDelayed) {
    const late = end == null ? 0 : Math.round((today - end) / DAY)
    return { tone: 'overdue', label: late > 0 ? `Delayed · ${days(late)}` : 'Delayed', fill: 100 }
  }

  if (today < start) {
    return { tone: 'upcoming', label: `Starts in ${days(Math.round((start - today) / DAY))}`, fill: 0 }
  }
  if (today === start && status !== 'InProgress') return { tone: 'upcoming', label: 'Starts today', fill: 0 }

  // Draft / Proposal / Planned (and any status the client does not know yet).
  if (status !== 'InProgress') return { tone: 'overdue', label: 'Start date passed', fill: 0 }

  if (end == null) return { tone: 'ongoing', label: 'Ongoing', fill: 100 }

  // Past the end but not flagged: the server has the last word on lateness, so
  // this reads as the last day rather than as a late project.
  const left = Math.max(0, Math.round((end - today) / DAY))
  return {
    tone: 'running',
    label: left === 0 ? 'Last day' : `${days(left)} left`,
    fill: elapsedShare(start, end, today),
  }
}
