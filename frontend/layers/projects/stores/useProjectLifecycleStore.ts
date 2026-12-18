import { PROJECT_ROUTES } from '../constants/project-routes'
import type { ProjectLifecycle } from '../types/project'

/**
 * Owns the lifecycle behind the project detail stepper — the project's status
 * transitions. Apart from `useProjectActivityStore` on purpose: that one pages
 * the audit trail, and sharing it would let one panel repage the other.
 *
 * A failed read leaves `null`; the stepper still draws every step from the
 * project's status, only undated. Asking for another project drops what is held
 * at once, and a read for an older project that settles after a newer one is
 * dropped too, so an A→B navigation never shows A's history on B.
 */
export const useProjectLifecycleStore = defineStore('projectLifecycle', () => {
  const lifecycle = ref<ProjectLifecycle | null>(null)
  const loading = ref(false)
  /** The project `lifecycle` belongs to, or is being read for. */
  const projectId = ref<string | null>(null)
  let latest = 0

  async function fetch(id: string) {
    const request = ++latest
    if (projectId.value !== id) lifecycle.value = null
    projectId.value = id
    loading.value = true
    try {
      const answer = await useApi().get<ProjectLifecycle>(PROJECT_ROUTES.lifecycle(id))
      if (request === latest) lifecycle.value = answer
    }
    catch {
      // useApi already surfaced the error; undated steps are still true.
      if (request === latest) lifecycle.value = null
    }
    finally {
      if (request === latest) loading.value = false
    }
  }

  return { lifecycle, loading, projectId, fetch }
})
