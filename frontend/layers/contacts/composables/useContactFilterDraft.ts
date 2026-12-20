/**
 * The contacts list's filters as a DRAFT, applied at once — shared by the
 * desktop popover (`ContactFilters`) and the phone sheet (`ContactFiltersSheet`).
 * Same shape as `usePartnerFilterDraft`.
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
import { DEFAULT_IS_ACTIVE, useContactsListStore } from '~~/layers/contacts/stores/useContactsListStore'

export interface ContactFilterDraft {
  isActive: boolean | undefined
  countryIds: string[]
  languageIds: string[]
  tagIds: string[]
}

export type StatusChoice = 'all' | 'active' | 'inactive'

/** Status as three segments. `isActive` is tri-state; a segment can't hold `undefined`. */
export const STATUS_OPTIONS: { label: string, value: StatusChoice }[] = [
  { label: 'Active', value: 'active' },
  { label: 'Inactive', value: 'inactive' },
  { label: 'All', value: 'all' },
]

export function toStatusChoice(isActive: boolean | undefined): StatusChoice {
  return isActive === undefined ? 'all' : isActive ? 'active' : 'inactive'
}

export function fromStatusChoice(choice: StatusChoice): boolean | undefined {
  return choice === 'all' ? undefined : choice === 'active'
}

function emptyDraft(): ContactFilterDraft {
  return { isActive: DEFAULT_IS_ACTIVE, countryIds: [], languageIds: [], tagIds: [] }
}

export function useContactFilterDraft(options: { withStatus: boolean }) {
  const store = useContactsListStore()
  const draft = reactive<ContactFilterDraft>(emptyDraft())

  /** Arrays are copied: an edit to the draft must never reach the store. */
  function seed() {
    Object.assign(draft, {
      isActive: store.isActive,
      countryIds: [...store.countryIds],
      languageIds: [...store.languageIds],
      tagIds: [...store.tagIds],
    } satisfies ContactFilterDraft)
  }

  /** Returns the draft to defaults (status → Active); nothing changes until `apply`. */
  function clear() {
    Object.assign(draft, emptyDraft())
  }

  async function apply() {
    if (options.withStatus) store.isActive = draft.isActive
    store.countryIds = [...draft.countryIds]
    store.languageIds = [...draft.languageIds]
    store.tagIds = [...draft.tagIds]
    await store.applyFilters()
  }

  // Badge: active groups the LIST is filtered by now — the store, not the draft.
  const activeCount = computed(() => {
    let n = 0
    if (options.withStatus && store.isActive !== DEFAULT_IS_ACTIVE) n++
    if (store.countryIds.length) n++
    if (store.languageIds.length) n++
    if (store.tagIds.length) n++
    return n
  })

  const statusChoice = computed<StatusChoice>({
    get: () => toStatusChoice(draft.isActive),
    set: (choice) => { draft.isActive = fromStatusChoice(choice) },
  })

  return { draft, seed, clear, apply, activeCount, statusChoice }
}
