import { TASK_ROUTES } from '../constants/task-routes'
import type { TaskDetail, CreateTaskPayload, UpdateTaskPayload } from '../types/task'
import { ok, fail, type StoreResult } from '~~/layers/shared/types/store-result'
import { isNotFound } from '~~/layers/shared/utils/httpStatus'

/**
 * Owns the state of a SINGLE task — the `/tasks/:id` detail page. Calls
 * `useApi()` directly; `fetchOne` degrades to a null entity on failure so the
 * page can show its unavailable state.
 *
 * Two mutations ride the detail, on ORTHOGONAL axes: `changeStatus` (progress)
 * and `setBlock` (health). Both are the same contract `useProjectStore` uses for
 * status/pause — the server returns the full task, which is ADOPTED WHOLESALE,
 * and a failure resyncs, because the controls that call them key off the current
 * status and a rejection means that status was stale.
 *
 * Adopting wholesale is not a stylistic choice on the block axis: cancelling a
 * blocked task clears the block SERVER-SIDE. Patching fields locally would leave
 * the blocked banner alive on a cancelled task.
 *
 * TWO READ PATHS, deliberately: `fetchOne` for a task the page does not have
 * yet (blanks first), `resync` for one already on screen (never blanks). A
 * rejected mutation is a NORMAL path here — it is why the resync exists — so it
 * must not be able to blank a record that exists. See `resync`.
 *
 * Distinct from `useTasksListStore` (the global list) — two task stores, two
 * query models, the same split the other modules make.
 */
export const useTaskStore = defineStore('task', () => {
  const current = ref<TaskDetail | null>(null)
  const loading = ref(false)
  const error = ref<string | null>(null)
  /** `fetchOne` failed because the task is not there for this user (404/403), not because the read failed. */
  const notFound = ref(false)

  async function fetchOne(id: string) {
    loading.value = true
    error.value = null
    notFound.value = false
    current.value = null
    try {
      const api = useApi()
      current.value = await api.get<TaskDetail>(TASK_ROUTES.get(id))
    }
    catch (e) {
      error.value = e instanceof Error ? e.message : 'Failed to load task'
      notFound.value = isNotFound(e)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Refreshes the task IN PLACE, for the resync a rejected mutation runs. The
   * distinction from `fetchOne` is the whole point of it existing:
   *
   *   `fetchOne` loads a task the page does not have yet. Blanking `current`
   *   first is correct there — it is what keeps task A off the screen while B
   *   loads, and what unmounts the detail panels so they refetch for the new id.
   *
   *   `resync` refreshes a task already on screen. Blanking would unmount that
   *   subtree for the duration of the GET: a spinner flash and a tab strip reset
   *   back to Overview on every rejection. Worse, if this GET fails too, the page
   *   would hold a null entity and render "Task not found" for a task that
   *   plainly exists — a transient blip turned into a lie about the record.
   *
   * So a failure here is SWALLOWED and the task already held is kept. The caller
   * reports its own failure, which is the one the user acted on; `useApi` has
   * already toasted this one. Keeping possibly-stale fields beats blanking a
   * record that exists — the resync is a correction, not the source of truth.
   */
  async function resync(id: string) {
    try {
      const api = useApi()
      current.value = await api.get<TaskDetail>(TASK_ROUTES.get(id))
    }
    catch {
      // Keep what we hold. See the doc above.
    }
  }

  /**
   * Creates a task. `POST` the flat write shape → the full task, adopted into
   * `current`. Failure leaves state untouched and returns the reason (the API
   * layer already toasted it), so the caller's form can keep its draft. Mirrors
   * `useProjectStore.create`.
   */
  async function create(payload: CreateTaskPayload): Promise<StoreResult<TaskDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const created = await api.post<TaskDetail>(
        TASK_ROUTES.list,
        payload as unknown as Record<string, unknown>,
      )
      current.value = created
      return ok(created)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to create task'
      error.value = message
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Edits the task — a full replace. The response is adopted into `current`,
   * which is what tells the pane (and through it the page) that the task changed.
   * Failure leaves state untouched and returns the reason, so the modal keeps
   * its draft. No resync, unlike the status/block moves: an edit is not keyed off
   * a status, so a rejection says nothing about what the screen holds being stale.
   */
  async function update(id: string, payload: UpdateTaskPayload): Promise<StoreResult<TaskDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const updated = await api.put<TaskDetail>(
        TASK_ROUTES.update(id),
        payload as unknown as Record<string, unknown>,
      )
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to update task'
      error.value = message
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Moves the task along the progress axis. The actor is taken from the
   * authenticated user server-side — never sent here. `reason` is omitted when
   * empty; the server records it only for `Cancelled`.
   */
  async function changeStatus(
    id: string,
    status: string,
    reason?: string,
  ): Promise<StoreResult<TaskDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const body: Record<string, unknown> = { status }
      if (reason) body.reason = reason
      const updated = await api.put<TaskDetail>(TASK_ROUTES.changeStatus(id), body)
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to change task status'
      error.value = message
      // useApi already toasted the server's explanation; resync so the menu
      // stops offering the move that was just rejected. `resync`, not
      // `fetchOne` — the task is already on screen. See its doc.
      await resync(id)
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Toggles the health axis. PUT `{ isBlocked, reason? }`; the server reads
   * `reason` only when blocking, and the operation is idempotent in both
   * directions — repeating it succeeds and changes nothing, so no local guard is
   * needed. Failure resyncs, because the block guard depends on the current
   * status.
   */
  async function setBlock(
    id: string,
    isBlocked: boolean,
    reason?: string,
  ): Promise<StoreResult<TaskDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const body: Record<string, unknown> = { isBlocked }
      if (reason) body.reason = reason
      const updated = await api.put<TaskDetail>(TASK_ROUTES.block(id), body)
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to change task block state'
      error.value = message
      await resync(id)
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }

  return { current, loading, error, notFound, fetchOne, create, update, changeStatus, setBlock }
})
