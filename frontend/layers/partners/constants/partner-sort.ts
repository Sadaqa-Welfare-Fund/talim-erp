/**
 * The four orders the partners endpoint accepts, each named in full.
 *
 * VALUES DERIVED FROM THE UNIONS, never written as loose strings: an
 * unrecognised `sortBy` falls back server-side WITHOUT erroring, so a typo would
 * ship as a control that appears to work and quietly changes nothing.
 *
 * A SINGLE SELECT RATHER THAN SORTABLE COLUMN HEADERS. Score orders the list
 * but has no column, and only Partner of the three columns can be ordered — a
 * header that looks clickable and does nothing teaches the reader that the
 * table is broken rather than that the endpoint is narrow.
 */
import type { PartnerSortBy, SortDirection } from '~~/layers/partners/types/partner'

export type PartnerSortChoice = `${PartnerSortBy}:${SortDirection}`

export const PARTNER_SORT_OPTIONS: { label: string, value: PartnerSortChoice }[] = [
  { label: 'Name (A–Z)', value: 'name:asc' },
  { label: 'Name (Z–A)', value: 'name:desc' },
  { label: 'Score (high to low)', value: 'assessmentScore:desc' },
  { label: 'Score (low to high)', value: 'assessmentScore:asc' },
]

/** The store holds the two halves; the control speaks one value. */
export function toSortChoice(by: PartnerSortBy | null, direction: SortDirection | null): PartnerSortChoice | null {
  return by && direction ? `${by}:${direction}` : null
}

/** Null clears the order, returning the list to the endpoint's own default. */
export function fromSortChoice(choice: PartnerSortChoice | null): { sortBy: PartnerSortBy | null, sortDirection: SortDirection | null } {
  if (!choice) return { sortBy: null, sortDirection: null }
  const [sortBy, sortDirection] = choice.split(':') as [PartnerSortBy, SortDirection]
  return { sortBy, sortDirection }
}
