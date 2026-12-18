/**
 * The partners list's filters as a DRAFT, applied at once — shared by the
 * desktop popover (`PartnerFilters`) and the phone sheet (`PartnerFiltersSheet`).
 *
 * `seed()` copies the store into the draft when the surface opens; edits stay
 * in the draft; `apply()` writes it back and fetches ONCE from page 1. Closing
 * without applying throws the draft out. Live apply cost a refetch per pick and
 * a list jumping under the reader's hand while they were still choosing.
 *
 * STATUS BELONGS TO WHOEVER SHOWS IT. On a desktop the bar holds Status, so the
 * popover (`withStatus: false`) never reads, counts nor writes it — writing a
 * stale copy back would undo a pick made in the bar. On a phone the bar holds
 * only the search, so the sheet takes Status in.
 *
 * Order rides along but is not a filter: it never counts.
 */
import { usePartnersStore } from '~~/layers/partners/stores/usePartnersStore'
import {
  fromSortChoice,
  toSortChoice,
  type PartnerSortChoice,
} from '~~/layers/partners/constants/partner-sort'

export interface PartnerFilterDraft {
  status: string | null
  riskLevel: string | null
  partnerTypeId: string | null
  mouSigned: boolean | undefined
  countryIds: string[]
  languageIds: string[]
  servedProgramAreaIds: string[]
  judgedProgramAreaIds: string[]
  redFlagIds: string[]
  tagIds: string[]
  sort: PartnerSortChoice | null
}

export type MouChoice = 'all' | 'yes' | 'no'

export const MOU_OPTIONS: { label: string, value: MouChoice }[] = [
  { label: 'Any', value: 'all' },
  { label: 'Yes', value: 'yes' },
  { label: 'No', value: 'no' },
]

function emptyDraft(): PartnerFilterDraft {
  return {
    status: null,
    riskLevel: null,
    partnerTypeId: null,
    mouSigned: undefined,
    countryIds: [],
    languageIds: [],
    servedProgramAreaIds: [],
    judgedProgramAreaIds: [],
    redFlagIds: [],
    tagIds: [],
    sort: null,
  }
}

export function usePartnerFilterDraft(options: { withStatus: boolean }) {
  const store = usePartnersStore()
  const draft = reactive<PartnerFilterDraft>(emptyDraft())

  /** Arrays are copied: an edit to the draft must never reach the store. */
  function seed() {
    Object.assign(draft, {
      status: store.status,
      riskLevel: store.riskLevel,
      partnerTypeId: store.partnerTypeId,
      mouSigned: store.mouSigned,
      countryIds: [...store.countryIds],
      languageIds: [...store.languageIds],
      servedProgramAreaIds: [...store.servedProgramAreaIds],
      judgedProgramAreaIds: [...store.judgedProgramAreaIds],
      redFlagIds: [...store.redFlagIds],
      tagIds: [...store.tagIds],
      sort: toSortChoice(store.sortBy, store.sortDirection),
    } satisfies PartnerFilterDraft)
  }

  /** Empties the draft; nothing changes until `apply`. */
  function clear() {
    Object.assign(draft, emptyDraft())
  }

  async function apply() {
    if (options.withStatus) store.status = draft.status
    store.riskLevel = draft.riskLevel
    store.partnerTypeId = draft.partnerTypeId
    store.mouSigned = draft.mouSigned
    store.countryIds = [...draft.countryIds]
    store.languageIds = [...draft.languageIds]
    store.servedProgramAreaIds = [...draft.servedProgramAreaIds]
    store.judgedProgramAreaIds = [...draft.judgedProgramAreaIds]
    store.redFlagIds = [...draft.redFlagIds]
    store.tagIds = [...draft.tagIds]
    const order = fromSortChoice(draft.sort)
    store.sortBy = order.sortBy
    store.sortDirection = order.sortDirection
    // One request for filters and order together; `setSort` would fetch again.
    await store.applyFilters()
  }

  // Badge: active groups the LIST is filtered by now — the store, not the draft.
  const activeCount = computed(() => {
    let n = 0
    if (options.withStatus && store.status != null) n++
    if (store.riskLevel != null) n++
    if (store.partnerTypeId != null) n++
    if (store.mouSigned !== undefined) n++
    if (store.countryIds.length) n++
    if (store.languageIds.length) n++
    if (store.servedProgramAreaIds.length) n++
    if (store.judgedProgramAreaIds.length) n++
    if (store.redFlagIds.length) n++
    if (store.tagIds.length) n++
    return n
  })

  // MoU tri-state. A segmented control can't hold `undefined`, so proxy through a code.
  const mouChoice = computed<MouChoice>({
    get: () => (draft.mouSigned === undefined ? 'all' : draft.mouSigned ? 'yes' : 'no'),
    set: (choice) => {
      draft.mouSigned = choice === 'all' ? undefined : choice === 'yes'
    },
  })

  return { draft, seed, clear, apply, activeCount, mouChoice }
}
