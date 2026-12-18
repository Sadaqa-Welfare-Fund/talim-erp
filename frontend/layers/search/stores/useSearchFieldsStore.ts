import { SEARCH_ROUTES } from '../constants/search-routes'
import type { SearchField, SearchFieldsResponse, SearchTypeStatuses } from '../types/search'

/**
 * useSearchFieldsStore — the filter field registry from `GET /search/fields`:
 * each field's operators, the types it applies to and where its values come
 * from, plus the statuses per type. Static and identical for every caller, so
 * it is asked for once per session and shared; concurrent callers share the
 * one request. A failure is remembered and the next call asks again.
 */
export const useSearchFieldsStore = defineStore('searchFields', () => {
  const fields = ref<SearchField[]>([])
  const statuses = ref<SearchTypeStatuses[]>([])
  const loaded = ref(false)
  const failed = ref(false)
  let inflight: Promise<void> | null = null

  const response = computed<SearchFieldsResponse>(() => ({ fields: fields.value, statuses: statuses.value }))

  function ensureLoaded(): Promise<void> {
    if (loaded.value) return Promise.resolve()
    if (inflight) return inflight
    inflight = (async () => {
      try {
        const res = await useApi().get<SearchFieldsResponse>(SEARCH_ROUTES.fields)
        fields.value = res.fields ?? []
        statuses.value = res.statuses ?? []
        loaded.value = true
        failed.value = false
      }
      catch {
        failed.value = true
      }
      finally {
        inflight = null
      }
    })()
    return inflight
  }

  const field = (name: string) => fields.value.find(f => f.name === name)

  return { fields, statuses, loaded, failed, response, ensureLoaded, field }
})
