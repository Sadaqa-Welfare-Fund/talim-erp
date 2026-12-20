/**
 * The projects list's filters as a DRAFT, applied at once — shared by the
 * desktop popover (`ProjectFilters`) and the phone sheet
 * (`ProjectFiltersSheet`). Same shape as `useCampaignFilterDraft`.
 *
 * `seed()` copies the store into the draft when the surface opens; edits stay
 * in the draft; `apply()` writes it back and fetches ONCE from page 1. Closing
 * without applying throws the draft out.
 *
 * STATUS IS SPLIT ON A DESKTOP. The bar holds All and the five working
 * statuses; the popover holds the two closed ones (Rejected, Cancelled) as
 * "Closed without delivery". The endpoint takes ONE status, so picking a
 * closed one replaces the bar's choice, and unpicking it hands the bar its own
 * choice back. The popover writes status only when its pick moved it — a stale
 * copy written back would undo a pick made in the bar meanwhile.
 *
 * On a phone the bar holds only the search, so the sheet takes every status.
 */
import { useProjectsListStore } from '~~/layers/projects/stores/useProjectsListStore'

export interface ProjectFilterDraft {
  status: string | null
  priority: string | null
  projectTypeIds: string[]
  countryIds: string[]
  tagIds: string[]
  from: string | null
  to: string | null
}

interface Option<T extends string> { label: string, value: T }

/** `all` stands for "no status param"; the rest are the enum names. */
export type StatusChoice = 'all' | 'Draft' | 'Proposal' | 'Planned' | 'InProgress' | 'Completed' | 'Rejected' | 'Cancelled'
export type ClosedStatus = 'Rejected' | 'Cancelled'

/** The bar's segments: All and the working statuses. */
export const STATUS_OPTIONS: Option<StatusChoice>[] = [
  { label: 'All', value: 'all' },
  { label: 'Draft', value: 'Draft' },
  { label: 'Proposal', value: 'Proposal' },
  { label: 'Planned', value: 'Planned' },
  { label: 'In progress', value: 'InProgress' },
  { label: 'Completed', value: 'Completed' },
]

/** Closed without delivery: in the popover, not the bar. */
export const CLOSED_STATUS_OPTIONS: Option<ClosedStatus>[] = [
  { label: 'Rejected', value: 'Rejected' },
  { label: 'Cancelled', value: 'Cancelled' },
]

/** Every status, for the phone sheet. */
export const ALL_STATUS_OPTIONS: Option<StatusChoice>[] = [...STATUS_OPTIONS, ...CLOSED_STATUS_OPTIONS]

export const PRIORITY_OPTIONS: Option<string>[] = [
  { label: 'Low', value: 'Low' },
  { label: 'Medium', value: 'Medium' },
  { label: 'High', value: 'High' },
  { label: 'Urgent', value: 'Urgent' },
]

export function isClosedStatus(status: string | null | undefined): status is ClosedStatus {
  return status === 'Rejected' || status === 'Cancelled'
}

export function toStatusChoice(status: string | null): StatusChoice {
  return (ALL_STATUS_OPTIONS.find((o) => o.value === status)?.value) ?? 'all'
}

export function fromStatusChoice(choice: StatusChoice): string | null {
  return choice === 'all' ? null : choice
}

function emptyDraft(): ProjectFilterDraft {
  return { status: null, priority: null, projectTypeIds: [], countryIds: [], tagIds: [], from: null, to: null }
}

export function useProjectFilterDraft(options: { withStatus: boolean }) {
  const store = useProjectsListStore()
  const draft = reactive<ProjectFilterDraft>(emptyDraft())

  /** The store's status when the surface opened: what unpicking returns to. */
  let seededStatus: string | null = null

  /** Arrays are copied: an edit to the draft must never reach the store. */
  function seed() {
    seededStatus = store.status
    Object.assign(draft, {
      status: store.status,
      priority: store.priority,
      projectTypeIds: [...store.projectTypeIds],
      countryIds: [...store.countryIds],
      tagIds: [...store.tagIds],
      from: store.from,
      to: store.to,
    } satisfies ProjectFilterDraft)
  }

  /** Empties the draft; nothing changes until `apply`. */
  function clear() {
    Object.assign(draft, emptyDraft())
  }

  async function apply() {
    if (options.withStatus || draft.status !== seededStatus) store.status = draft.status
    store.priority = draft.priority
    store.projectTypeIds = [...draft.projectTypeIds]
    store.countryIds = [...draft.countryIds]
    store.tagIds = [...draft.tagIds]
    store.from = draft.from
    store.to = draft.to
    await store.applyFilters()
  }

  // Badge: active groups the LIST is filtered by now — the store, not the draft.
  // The date window counts once: From and To are one "Running between" filter.
  // On a desktop a working status is the bar's to show; a closed one is ours.
  const activeCount = computed(() => {
    let n = 0
    if (options.withStatus ? store.status != null : isClosedStatus(store.status)) n++
    if (store.priority != null) n++
    if (store.projectTypeIds.length) n++
    if (store.countryIds.length) n++
    if (store.from != null || store.to != null) n++
    if (store.tagIds.length) n++
    return n
  })

  /** Phone: any status, `all` for none. */
  const statusChoice = computed<StatusChoice>({
    get: () => toStatusChoice(draft.status),
    set: (choice) => { draft.status = fromStatusChoice(choice) },
  })

  /**
   * Desktop: the closed pick. Unpicking returns to the bar's own choice, or to
   * none when the list was filtered by a closed status to begin with.
   */
  const closedStatus = computed<ClosedStatus | null>({
    get: () => (isClosedStatus(draft.status) ? draft.status : null),
    set: (value) => {
      draft.status = value ?? (isClosedStatus(seededStatus) ? null : seededStatus)
    },
  })

  // ── Date-window bridge: AppDatePicker holds Date, the draft holds ISO days. ──
  // `toIsoDate` reads the LOCAL parts; `toISOString()` would report the UTC day
  // and shift every filter back a day for a caller east of UTC. Reading back,
  // the ISO day is built from its parts — `new Date('YYYY-MM-DD')` is UTC
  // midnight, the day before for a caller west of UTC.
  const { toIsoDate } = useAppFormatters()
  function dateModel(key: 'from' | 'to') {
    return computed<Date | null>({
      get: () => {
        const iso = draft[key]
        if (!iso) return null
        const [y, m, d] = iso.slice(0, 10).split('-').map(Number)
        return new Date(y!, m! - 1, d!)
      },
      set: (d) => { draft[key] = d ? toIsoDate(d) : null },
    })
  }
  const fromDate = dateModel('from')
  const toDate = dateModel('to')

  return { draft, seed, clear, apply, activeCount, statusChoice, closedStatus, fromDate, toDate }
}
