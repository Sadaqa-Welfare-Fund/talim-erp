/**
 * The campaigns list's filters as a DRAFT, applied at once — shared by the
 * desktop popover (`CampaignFilters`) and the phone sheet
 * (`CampaignFiltersSheet`). Same shape as `useContactFilterDraft`.
 *
 * `seed()` copies the store into the draft when the surface opens; edits stay
 * in the draft; `apply()` writes it back and fetches ONCE from page 1. Closing
 * without applying throws the draft out.
 *
 * STATUS BELONGS TO WHOEVER SHOWS IT. On a desktop the bar holds Status, so the
 * popover (`withStatus: false`) never reads, counts nor writes it — writing a
 * stale copy back would undo a pick made in the bar. On a phone the bar holds
 * only the search, so the sheet takes Status in.
 */
import { useCampaignsListStore } from '~~/layers/campaigns/stores/useCampaignsListStore'

export interface CampaignFilterDraft {
  status: string | null
  campaignTypeIds: string[]
  tagIds: string[]
  from: string | null
  to: string | null
  includeArchived: boolean
}

/** `all` stands for "no status param"; the rest are the SmartEnum names. */
export type StatusChoice = 'all' | 'Draft' | 'Planned' | 'Active' | 'Completed'

/**
 * All and the four working statuses. ARCHIVED IS NOT A SEGMENT: the server
 * hides it by default and the Include archived switch brings it back — one way
 * in, not two.
 */
export const STATUS_OPTIONS: { label: string, value: StatusChoice }[] = [
  { label: 'All', value: 'all' },
  { label: 'Draft', value: 'Draft' },
  { label: 'Planned', value: 'Planned' },
  { label: 'Active', value: 'Active' },
  { label: 'Completed', value: 'Completed' },
]

export function toStatusChoice(status: string | null): StatusChoice {
  return (STATUS_OPTIONS.find((o) => o.value === status)?.value) ?? 'all'
}

export function fromStatusChoice(choice: StatusChoice): string | null {
  return choice === 'all' ? null : choice
}

function emptyDraft(): CampaignFilterDraft {
  return { status: null, campaignTypeIds: [], tagIds: [], from: null, to: null, includeArchived: false }
}

export function useCampaignFilterDraft(options: { withStatus: boolean }) {
  const store = useCampaignsListStore()
  const draft = reactive<CampaignFilterDraft>(emptyDraft())

  /** Arrays are copied: an edit to the draft must never reach the store. */
  function seed() {
    Object.assign(draft, {
      status: store.status,
      campaignTypeIds: [...store.campaignTypeIds],
      tagIds: [...store.tagIds],
      from: store.from,
      to: store.to,
      includeArchived: store.includeArchived,
    } satisfies CampaignFilterDraft)
  }

  /** Empties the draft; nothing changes until `apply`. */
  function clear() {
    Object.assign(draft, emptyDraft())
  }

  async function apply() {
    if (options.withStatus) store.status = draft.status
    store.campaignTypeIds = [...draft.campaignTypeIds]
    store.tagIds = [...draft.tagIds]
    store.from = draft.from
    store.to = draft.to
    store.includeArchived = draft.includeArchived
    await store.applyFilters()
  }

  // Badge: active groups the LIST is filtered by now — the store, not the draft.
  // The date window counts once: From and To are one "Running between" filter.
  const activeCount = computed(() => {
    let n = 0
    if (options.withStatus && store.status != null) n++
    if (store.campaignTypeIds.length) n++
    if (store.from != null || store.to != null) n++
    if (store.tagIds.length) n++
    if (store.includeArchived) n++
    return n
  })

  const statusChoice = computed<StatusChoice>({
    get: () => toStatusChoice(draft.status),
    set: (choice) => { draft.status = fromStatusChoice(choice) },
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

  return { draft, seed, clear, apply, activeCount, statusChoice, fromDate, toDate }
}
