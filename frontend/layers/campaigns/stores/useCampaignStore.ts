import { CAMPAIGN_ROUTES } from '../constants/campaign-routes'
import type { CampaignDetail, UpdateCampaignPayload, CreateCampaignPayload } from '../types/campaign'
import type { CampaignStatusCode } from '../constants/campaign-status'
import { ok, fail, type StoreResult } from '~~/layers/shared/types/store-result'
import { isNotFound } from '~~/layers/shared/utils/httpStatus'

/**
 * Owns the state of a SINGLE campaign (the detail page). Calls `useApi()`
 * directly; `fetchOne` degrades to a null entity on failure. Mirrors
 * `usePartnerStore`.
 */
export const useCampaignStore = defineStore('campaign', () => {
  const current = ref<CampaignDetail | null>(null)
  const loading = ref(false)
  const error = ref<string | null>(null)
  /** `fetchOne` failed because the campaign is not there for this user (404/403), not because the read failed. */
  const notFound = ref(false)

  async function fetchOne(id: string) {
    loading.value = true
    error.value = null
    notFound.value = false
    current.value = null
    try {
      const api = useApi()
      current.value = await api.get<CampaignDetail>(CAMPAIGN_ROUTES.get(id))
    }
    catch (e) {
      error.value = e instanceof Error ? e.message : 'Failed to load campaign'
      notFound.value = isNotFound(e)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Moves the campaign to `target` via the lifecycle endpoint. Send the
   * DESTINATION status; the server resolves the operation. Success adopts the
   * full campaign. Failure means the local status was stale (the UI only offers
   * legal moves), so refetch to resync the menu — mirroring
   * `usePartnerStore.changeStatus`. `useApi` has already toasted the server's
   * exact reason ("Cannot transition …").
   */
  async function changeStatus(id: string, target: CampaignStatusCode): Promise<StoreResult<CampaignDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const updated = await api.put<CampaignDetail>(CAMPAIGN_ROUTES.changeStatus(id), { status: target })
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to change campaign status'
      await fetchOne(id)
      error.value = message
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Creates a campaign. `POST` → the full campaign, adopted into `current`.
   * Failure leaves state untouched and returns the reason (the API layer already
   * toasted it). Mirrors `useContactStore.create`.
   */
  async function create(payload: CreateCampaignPayload): Promise<StoreResult<CampaignDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const created = await api.post<CampaignDetail>(
        CAMPAIGN_ROUTES.create,
        payload as unknown as Record<string, unknown>,
      )
      current.value = created
      return ok(created)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to create campaign'
      error.value = message
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Replaces the campaign profile — a FULL REPLACE. Does not touch status.
   * Failure keeps `current` (the form still holds the user's edits), mirroring
   * `usePartnerStore.updateProfile`.
   */
  async function update(id: string, payload: UpdateCampaignPayload): Promise<StoreResult<CampaignDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const updated = await api.put<CampaignDetail>(
        CAMPAIGN_ROUTES.update(id),
        payload as unknown as Record<string, unknown>,
      )
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to update campaign'
      error.value = message
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }


  /**
   * Replaces the tag set through its own endpoint — the details tags card. Never through `update`: that is a full
   * replace, so a card resending the whole campaign would clear any field its copy got wrong. Leaves `loading` alone:
   * that flag means a READ, and the detail page drops to its spinner while it is set.
   */
  async function setTags(id: string, tagIds: string[]): Promise<StoreResult<CampaignDetail>> {
    error.value = null
    try {
      const api = useApi()
      const updated = await api.put<CampaignDetail>(CAMPAIGN_ROUTES.tags(id), { tagIds })
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to update the tags'
      error.value = message
      return fail(message)
    }
  }

  return { current, loading, error, notFound, fetchOne, changeStatus, create, update, setTags }
})
