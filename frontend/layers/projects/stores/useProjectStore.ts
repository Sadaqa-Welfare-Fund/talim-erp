import { PROJECT_ROUTES } from '../constants/project-routes'
import type { ProjectDetail, CreateProjectPayload, UpdateProjectPayload } from '../types/project'
import { ok, fail, type StoreResult } from '~~/layers/shared/types/store-result'
import { isNotFound } from '~~/layers/shared/utils/httpStatus'

/**
 * Owns the state of a SINGLE project — the `/projects/:id` detail page. Calls
 * `useApi()` directly; `fetchOne` degrades to a null entity on failure so the
 * page can show a not-found state.
 *
 * Two mutations ride the detail: `changeStatus` (progress axis) and `setPause`
 * (health axis). Both are transactional and return the full project, adopted
 * wholesale; both resync on failure, because the controls that call them key off
 * the current status, and a rejection means that status was stale.
 *
 * Distinct from `useProjectsStore` (the partner-tab panel, fixed page size 5)
 * and `useProjectsListStore` (the global list) — three project stores, each a
 * different query model, the same split the other modules make.
 */
export const useProjectStore = defineStore('project', () => {
  const current = ref<ProjectDetail | null>(null)
  const loading = ref(false)
  const error = ref<string | null>(null)
  /** `fetchOne` failed because the project is not there for this user (404/403), not because the read failed. */
  const notFound = ref(false)

  async function fetchOne(id: string) {
    loading.value = true
    error.value = null
    notFound.value = false
    current.value = null
    try {
      const api = useApi()
      current.value = await api.get<ProjectDetail>(PROJECT_ROUTES.get(id))
    }
    catch (e) {
      error.value = e instanceof Error ? e.message : 'Failed to load project'
      notFound.value = isNotFound(e)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Creates a project. `POST` the flat write shape → the full project, adopted
   * into `current`. Failure leaves state untouched and returns the reason (the
   * API layer already toasted it). Mirrors `useContactStore.create`.
   */
  async function create(payload: CreateProjectPayload): Promise<StoreResult<ProjectDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const created = await api.post<ProjectDetail>(
        PROJECT_ROUTES.create,
        payload as unknown as Record<string, unknown>,
      )
      current.value = created
      return ok(created)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to create project'
      error.value = message
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Full-replaces the project's editable detail slice. `PUT` → the full project,
   * adopted into `current`. Failure leaves `current` as it was — the form still
   * holds the user's edits, so refetching would destroy them. Mirrors
   * `useContactStore.update`.
   */
  async function update(id: string, payload: UpdateProjectPayload): Promise<StoreResult<ProjectDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const updated = await api.put<ProjectDetail>(
        PROJECT_ROUTES.update(id),
        payload as unknown as Record<string, unknown>,
      )
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to update project'
      error.value = message
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Moves the project along the progress axis. The actor is taken from the
   * authenticated user server-side — never sent here. `reason` is omitted when
   * empty; the server enforces its own rule (required for `Rejected`).
   */
  async function changeStatus(
    id: string,
    status: string,
    reason?: string,
  ): Promise<StoreResult<ProjectDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const body: Record<string, unknown> = { status }
      if (reason) body.reason = reason
      const updated = await api.put<ProjectDetail>(PROJECT_ROUTES.changeStatus(id), body)
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to change project status'
      // useApi already toasted the server's explanation; resync so the menu
      // stops offering the move that was just rejected. `fetchOne` clears
      // `error`, so record the failure after it settles.
      await fetchOne(id)
      error.value = message
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Toggles the health axis. `POST /pause` with `{ isPaused, reason? }`; the
   * server reads `reason` only when pausing. Failure resyncs, because the pause
   * guard depends on the current status.
   */
  async function setPause(
    id: string,
    isPaused: boolean,
    reason?: string,
  ): Promise<StoreResult<ProjectDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const body: Record<string, unknown> = { isPaused }
      if (reason) body.reason = reason
      const updated = await api.post<ProjectDetail>(PROJECT_ROUTES.pause(id), body)
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to change project pause state'
      await fetchOne(id)
      error.value = message
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }


  /**
   * Replaces the tag set through its own endpoint — the details tags card. Never through `update`: that is a full
   * replace, so a card resending the whole project would clear any field its copy got wrong. Leaves `loading` alone:
   * that flag means a READ, and the detail page drops to its spinner while it is set.
   */
  async function setTags(id: string, tagIds: string[]): Promise<StoreResult<ProjectDetail>> {
    error.value = null
    try {
      const api = useApi()
      const updated = await api.put<ProjectDetail>(PROJECT_ROUTES.tags(id), { tagIds })
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to update the tags'
      error.value = message
      return fail(message)
    }
  }

  return { current, loading, error, notFound, fetchOne, create, update, changeStatus, setPause, setTags }
})
