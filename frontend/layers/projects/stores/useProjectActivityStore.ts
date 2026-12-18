import { PROJECT_ROUTES } from '../constants/project-routes'
import type { ProjectActivityEntry, ProjectActivityPage } from '../types/project'

/** Fixed, not user-configurable — the same five the partner/contact panels use. */
const PAGE_SIZE = 5

/**
 * Owns a project's audit trail — a paged collection, apart from
 * `useProjectStore`. A direct mirror of `usePartnerActivityStore`: the query
 * (incl. the project id) is owned here, pages REPLACE, and the paginator's
 * zero-based page is translated to the API's one-based page in one place.
 */
export const useProjectActivityStore = defineStore('projectActivity', () => {
  const items = ref<ProjectActivityEntry[]>([])
  const loading = ref(false)
  const projectId = ref<string | null>(null)
  const pageNumber = ref(1)
  const totalCount = ref(0)
  const totalPages = ref(0)

  async function load() {
    if (!projectId.value) return
    loading.value = true
    try {
      const api = useApi()
      const res = await api.get<ProjectActivityPage>(PROJECT_ROUTES.activity(projectId.value), {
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

  /** Loads the newest page for a project, replacing anything held. */
  function loadFor(id: string) {
    projectId.value = id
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
