import { TASK_ROUTES } from '../constants/task-routes'
import type { TaskActivityEntry, TaskActivityPage } from '../types/task'

/** Fixed, not user-configurable — the same five every other audit panel uses. */
const PAGE_SIZE = 5

/**
 * Owns a task's activity trail — a paged collection, apart from `useTaskStore`.
 * A direct mirror of `useProjectActivityStore`: the query (incl. the task id) is
 * owned here, pages REPLACE, and the paginator's zero-based page is translated
 * to the API's one-based page in one place.
 *
 * Note the endpoint returns 200 with an EMPTY PAGE for a task that does not
 * exist, rather than 404 — the log is a separate aggregate with no foreign key.
 * So an empty trail and an unknown id are indistinguishable here, and the panel
 * shows the same empty state for both. That is not a gap to work around; there
 * is nothing on this side of the query that could tell them apart.
 */
export const useTaskActivityStore = defineStore('taskActivity', () => {
  const items = ref<TaskActivityEntry[]>([])
  const loading = ref(false)
  const taskId = ref<string | null>(null)
  const pageNumber = ref(1)
  const totalCount = ref(0)
  const totalPages = ref(0)

  async function load() {
    if (!taskId.value) return
    loading.value = true
    try {
      const api = useApi()
      const res = await api.get<TaskActivityPage>(TASK_ROUTES.activity(taskId.value), {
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

  /** Loads the newest page for a task, replacing anything held. */
  function loadFor(id: string) {
    taskId.value = id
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
