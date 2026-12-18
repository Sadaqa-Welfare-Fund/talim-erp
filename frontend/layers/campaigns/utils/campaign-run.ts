import type { CampaignListItem } from '../types/campaign'

/**
 * Where a campaign stands inside its own window, read from the list row alone
 * (`startDate`, `endDate`, `status`) — no extra request.
 *
 * - `running`  Active, today inside the window: days left, bar filled by the share elapsed.
 * - `upcoming` Draft/Planned, start still ahead: days until it starts.
 * - `overdue`  the act-on-me state: Active past its end, or Draft/Planned past its start.
 * - `ended`    Completed/Archived: the end date, bar full.
 */
export type CampaignRunTone = 'running' | 'upcoming' | 'overdue' | 'ended'

export interface CampaignRun {
  tone: CampaignRunTone
  label: string
  /** Bar fill, 0–100. */
  fill: number
}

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

export function campaignRun(
  c: Pick<CampaignListItem, 'startDate' | 'endDate' | 'status'>,
  now: Date = new Date(),
): CampaignRun {
  const today = localDay(now)
  const start = day(c.startDate)
  const end = day(c.endDate)
  const status = c.status.id

  if (status === 'Completed' || status === 'Archived') {
    const otherYear = new Date(end).getUTCFullYear() !== new Date(today).getUTCFullYear()
    return { tone: 'ended', label: `Ended ${short(end, otherYear)}`, fill: 100 }
  }

  if (status === 'Active') {
    if (today > end) {
      return { tone: 'overdue', label: `Past end · ${days(Math.round((today - end) / DAY))}`, fill: 100 }
    }
    const total = Math.round((end - start) / DAY) + 1
    const elapsed = Math.round((today - start) / DAY) + 1
    const left = total - elapsed
    return {
      tone: 'running',
      label: left === 0 ? 'Last day' : `${days(left)} left`,
      fill: Math.min(100, Math.max(0, Math.round((elapsed / total) * 100))),
    }
  }

  // Draft / Planned (and any status the client does not know yet).
  if (today < start) {
    return { tone: 'upcoming', label: `Starts in ${days(Math.round((start - today) / DAY))}`, fill: 0 }
  }
  if (today === start) return { tone: 'upcoming', label: 'Starts today', fill: 0 }
  return { tone: 'overdue', label: 'Start date passed', fill: 0 }
}

/** How long the campaign runs, first and last day both counted ("15 days"). */
export function campaignLength(c: Pick<CampaignListItem, 'startDate' | 'endDate'>): string {
  return days(Math.round((day(c.endDate) - day(c.startDate)) / DAY) + 1)
}
