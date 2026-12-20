import { SRM_ROUTES } from '~~/layers/shared/constants/srm-routes'
import type { MeOverview } from '~~/layers/shared/types/me-overview'

/**
 * Owns the personal dashboard overview for the current caller: their own
 * tasks, projects, and campaigns due soon. Unlike the module-portfolio
 * composite (`SRM_ROUTES.overview`, no longer consumed by any page — see its
 * own comment), this endpoint takes no parameters — there is no module
 * intersection to compute, since the response is scoped to the caller
 * already.
 *
 * `forbidden: 'soft'` so a caller lacking `srm.access` gets an empty
 * dashboard instead of a redirect.
 */
export const useMeOverviewStore = defineStore('srmMeOverview', () => {
  const overview = ref<MeOverview | null>(null)
  const loading = ref(false)
  const error = ref<string | null>(null)

  async function fetch() {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      overview.value = await api.get<MeOverview>(SRM_ROUTES.meOverview, undefined, { forbidden: 'soft' })
    }
    catch (e) {
      error.value = e instanceof Error ? e.message : 'Failed to load your dashboard'
    }
    finally {
      loading.value = false
    }
  }

  return { overview, loading, error, fetch }
})
