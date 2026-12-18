import { CAMPAIGN_ROUTES } from '../constants/campaign-routes'
import type { CampaignActivityEntry, CampaignActivityPage } from '../types/campaign'

/** Fixed, not user-configurable — the same five the partner/contact panels use. */
const PAGE_SIZE = 5

/**
 * Owns a campaign's audit trail — a paged collection, apart from
 * `useCampaignStore`. A direct mirror of `usePartnerActivityStore`: the query
 * (incl. the campaign id) is owned here, pages REPLACE, and the paginator's
 * zero-based page is translated to the API's one-based page in one place.
 */
export const useCampaignActivityStore = defineStore('campaignActivity', () => {
  const items = ref<CampaignActivityEntry[]>([])
  const loading = ref(false)
  const campaignId = ref<string | null>(null)
  const pageNumber = ref(1)
  const totalCount = ref(0)
  const totalPages = ref(0)

  async function load() {
    if (!campaignId.value) return
    loading.value = true
    try {
      const api = useApi()
      const res = await api.get<CampaignActivityPage>(CAMPAIGN_ROUTES.activity(campaignId.value), {
        pageNumber: pageNumber.value,
        pageSize: PAGE_SIZE,
      })
      items.value = res.items
      pageNumber.value = res.page
      totalCount.value = res.totalCount
      totalPages.value = res.totalPages
    }
    catch {
      // useApi already surfaced the error; keep whatever we hold.
    }
    finally {
      loading.value = false
    }
  }

  /** Loads the newest page for a campaign, replacing anything held. */
  function loadFor(id: string) {
    campaignId.value = id
    pageNumber.value = 1
    items.value = []
    return load()
  }

  /** Moves to another page of the trail. */
  function setPage({ page }: { page: number }) {
    pageNumber.value = page + 1
    return load()
  }

  return { items, loading, pageNumber, totalCount, totalPages, pageSize: PAGE_SIZE, loadFor, setPage }
})
