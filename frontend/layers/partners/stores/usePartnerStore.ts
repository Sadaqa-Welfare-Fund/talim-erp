import { PARTNER_ROUTES } from '../constants/partner-routes'
import type {
  CreatePartnerBankAccount,
  CreatePartnerPayload,
  PartnerDetail,
  PartnerStatusCode,
  UpdateCompliancePayload,
  UpdatePartnerProfilePayload,
} from '../types/partner'
import { ok, fail, type StoreResult } from '~~/layers/shared/types/store-result'
import type { ProblemDetails } from '~/types'
import { isNotFound } from '~~/layers/shared/utils/httpStatus'
import { buildProfilePayload, formStateFrom } from '../constants/partner-form'

/**
 * Owns the state of a SINGLE partner (the detail page + create). Calls
 * `useApi()` directly (no repository seam). `fetchOne` degrades to a null entity
 * on failure; `create` returns a `StoreResult` so the form can branch.
 */
export const usePartnerStore = defineStore('partner', () => {
  const current = ref<PartnerDetail | null>(null)
  /** Arriving: `fetchOne` only. A screen gated on this is waiting for a partner. */
  const loading = ref(false)
  /**
   * A COUNT, NOT A FLAG, and that is the whole reason it is not a `ref(false)`.
   *
   * The writes share one signal, so two of them in flight together share one
   * `finally` — and a boolean lets the first to settle publish "done" on behalf
   * of the second, re-enabling a Save button whose request is still out. A
   * counter cannot: the signal falls only when the last write returns.
   *
   * Nothing on screen is known to start two at once today — a modal blocks the
   * row behind it, and the tab strip is `lazy`, so only the open tab is
   * mounted — which is exactly why a boolean would have looked correct until
   * some later screen quietly stopped being exclusive.
   */
  const writesInFlight = ref(0)

  /**
   * Writing: every mutation here, and nothing else.
   *
   * SPLIT FROM `loading` BECAUSE ONE FLAG CANNOT ANSWER BOTH QUESTIONS, and the
   * screens ask them for opposite reasons: a reader gates its skeleton on "is
   * there a partner yet", a submit button gates itself on "is my write out".
   * Sharing one ref made every writer speak for all the others — the compliance
   * modal's Save sat spinning because an approval fired from the same tab a
   * moment earlier was still in flight, and the edit page swapped the user's
   * form for a spinner while saving it.
   *
   * `PartnerMouActions` and `PartnerApprovalActions` still keep their own local
   * `pending` and never read this: they sit side by side in one row, so each
   * needs to say whether ITS OWN act is out, which no store-wide signal can.
   *
   * Mirrors `usePartnerAssessmentStore`, which splits `loading` from `saving`
   * for the same reason.
   */
  const saving = computed(() => writesInFlight.value > 0)
  const error = ref<string | null>(null)
  /** `fetchOne` failed because the partner is not there for this user (404/403), not because the read failed. */
  const notFound = ref(false)

  /**
   * Guards against out-of-order responses: only the newest `fetchOne` may write.
   * The detail page re-fetches on a route-param change, so navigating between
   * two partners can leave a slow first response in flight — without this, it
   * lands last and shows the partner the user navigated AWAY from.
   */
  let requestToken = 0

  async function fetchOne(id: string) {
    const token = ++requestToken
    loading.value = true
    error.value = null
    notFound.value = false
    current.value = null
    try {
      const api = useApi()
      const partner = await api.get<PartnerDetail>(PARTNER_ROUTES.get(id))
      if (token !== requestToken) return
      current.value = partner
    }
    catch (e) {
      // useApi already surfaces a toast; record the message so the page can
      // show an error/not-found state. Do not rethrow — `current` stays null.
      if (token !== requestToken) return
      error.value = e instanceof Error ? e.message : 'Failed to load partner'
      notFound.value = isNotFound(e)
    }
    finally {
      // A superseded request must not clear the flag the newest one still owns.
      if (token === requestToken) loading.value = false
    }
  }

  /**
   * Re-reads the partner IN PLACE, keeping whatever is on screen until the new
   * copy lands.
   *
   * `fetchOne` blanks `current` first, deliberately: navigating from partner A
   * to partner B must not show B's page wearing A's data. That is exactly wrong
   * after a write to the SAME partner — the detail page renders its empty state
   * while `current` is null, so the tab strip would unmount mid-action and come
   * back on Overview. The user would submit a rating and watch the page they
   * were reading disappear and return somewhere else.
   *
   * Split for the same reason `usePartnerAssessmentStore` splits `load` from
   * `refresh`: one is arriving, the other is staying.
   *
   * WHAT IT IS FOR. Several figures on the detail are SERVER-COMPUTED and move
   * because of writes that do not return the partner — `assessmentScore` is the
   * stored projection, recomputed inside the transaction of every rating
   * recorded or retracted. The assessment endpoints answer with ratings, not
   * with a partner, so nothing else brings the new figure back.
   *
   * A failure leaves `current` alone. There is a partner on screen and it was
   * right a moment ago; replacing it with an error state because a background
   * refresh failed would take away more than the staleness costs.
   */
  async function refreshCurrent() {
    const id = current.value?.id
    if (!id) return
    const token = ++requestToken
    try {
      const api = useApi()
      const partner = await api.get<PartnerDetail>(PARTNER_ROUTES.get(id))
      if (token !== requestToken) return
      current.value = partner
    }
    catch {
      // useApi already surfaced it. Keep what is on screen.
    }
  }

  async function create(payload: CreatePartnerPayload): Promise<StoreResult<PartnerDetail>> {
    writesInFlight.value++
    error.value = null
    try {
      const api = useApi()
      const created = await api.post<PartnerDetail>(
        PARTNER_ROUTES.create,
        payload as unknown as Record<string, unknown>,
      )
      current.value = created
      return ok(created)
    }
    catch (e) {
      const problem = (e as { data?: ProblemDetails } | undefined)?.data
      const message = problem?.detail ?? problem?.title
        ?? (e instanceof Error ? e.message : 'Failed to create partner')
      error.value = message
      // The field dictionary rides along so the form can put a message on the field it belongs to. useApi has
      // already toasted its own summary of the same failure by the time this catch runs; that toast and this
      // dictionary are two views of one error, not a duplicate report.
      return fail(message, problem?.errors)
    }
    finally {
      writesInFlight.value--
    }
  }

  /**
   * Moves the partner to `target` via the lifecycle router.
   *
   * Success returns 200 with the full updated partner, so the response is
   * adopted wholesale — a local `status` patch would miss the other fields a
   * transition can touch. Failure carries no partner state and means the local
   * status was stale (the UI only offers legal moves), so we refetch: the
   * transition table stays optimistic and every disagreement resolves toward
   * the server.
   */
  async function changeStatus(
    id: string,
    target: PartnerStatusCode,
  ): Promise<StoreResult<PartnerDetail>> {
    writesInFlight.value++
    error.value = null
    try {
      const api = useApi()
      const updated = await api.put<PartnerDetail>(PARTNER_ROUTES.changeStatus(id), {
        status: target,
      })
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to change partner status'
      // useApi already toasted the server's own explanation; resync so the menu
      // stops offering the move that was just rejected. `fetchOne` clears
      // `error`, so record the failure after it settles.
      await fetchOne(id)
      error.value = message
      return fail(message)
    }
    finally {
      writesInFlight.value--
    }
  }

  /**
   * Sets or revokes the partner's approval for new projects.
   *
   * Success mirrors `changeStatus` — 200 carries the full partner, so the
   * response is adopted wholesale. Failure deliberately does NOT: the approval
   * control derives its one available action from `approvedForNewProjects`
   * itself, not from a client-side rule table, so a failed request leaves a
   * control that is still correct. There is nothing stale to resync.
   */
  async function setApproval(
    id: string,
    approved: boolean,
    reason?: string,
  ): Promise<StoreResult<PartnerDetail>> {
    writesInFlight.value++
    error.value = null
    try {
      const api = useApi()
      const body: Record<string, unknown> = { approved }
      if (reason) body.reason = reason
      const updated = await api.put<PartnerDetail>(PARTNER_ROUTES.setApproval(id), body)
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      // useApi already toasted the server's explanation; nothing changed, so
      // leave `current` as it was.
      const message = e instanceof Error ? e.message : 'Failed to change partner approval'
      error.value = message
      return fail(message)
    }
    finally {
      writesInFlight.value--
    }
  }

  /**
   * Records the partner's memorandum of understanding as signed.
   *
   * ONE WAY, and the only irreversible act in this store. Nothing unsigns it —
   * the control disappears once `mouSigned` is true — so the caller confirms
   * before reaching here. Compare `setApproval`, which flips back on a second
   * click and asks nothing.
   *
   * `POST`, AND WITH NO BODY. Alone among the writes here: the endpoint names
   * no field, it registers an act, and the timestamp and actor it records come
   * from the server rather than from us. Sent as `PUT` it answers 405.
   *
   * Success mirrors the other governance writes: 200 carries the full partner
   * and is adopted whole. Failure does NOT resync, following `setApproval` —
   * but the reason is thinner than it looks, so read on before copying it.
   *
   * ⚠ THE BACKEND DOES NOT GUARD THE LATCH; THIS CLIENT DOES. `SignMou` runs
   * no state check, so a second call re-stamps: the original date and signer
   * are overwritten and a second `MouSigned` entry joins the activity log. The
   * only thing standing between a signed MoU and a rewritten one is the `v-if`
   * on the control — which is as fresh as the last response adopted, and goes
   * stale the moment somebody else signs while this page is open. The
   * confirmation dialog widens that window on purpose, because a human reads
   * before accepting.
   *
   * Nothing here can close it. The endpoint takes no body, so there is no
   * version or precondition to send, and re-reading before the dialog would
   * narrow the window at the cost of a request per click without shutting it.
   * The fix belongs to `Partner.SignMou`, which sits twelve lines below a
   * method that already early-returns for exactly this reason.
   *
   * IF THAT GUARD ARRIVES AS A 409, THE NO-RESYNC ABOVE BECOMES WRONG. Its
   * premise is that availability comes from `mouSigned` on the partner itself,
   * so a rejection cannot leave the control offering something impossible — and
   * a 409 means precisely that our `mouSigned` was stale and it was. That is
   * the `changeStatus` failure mode, and it would need the `changeStatus`
   * handling. An idempotent 200 keeps this code correct as written.
   */
  async function signMou(id: string): Promise<StoreResult<PartnerDetail>> {
    writesInFlight.value++
    error.value = null
    try {
      const api = useApi()
      // No second argument. `{}` would serialise an empty object onto an
      // endpoint that reads nothing, which reads as a payload someone forgot
      // to fill in.
      const updated = await api.post<PartnerDetail>(PARTNER_ROUTES.signMou(id))
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      // useApi already toasted the server's explanation; nothing changed, so
      // leave `current` as it was.
      const message = e instanceof Error ? e.message : 'Failed to record the MoU'
      error.value = message
      return fail(message)
    }
    finally {
      writesInFlight.value--
    }
  }

  /**
   * Replaces the partner's PROFILE — what it is: identity, contact, address,
   * operational scope and bank accounts.
   *
   * FULL REPLACE. The payload must already carry every field this endpoint
   * owns, including ones the user never touched: an omitted `countryIds` does
   * not mean "leave the countries alone", it empties them. Building that payload
   * is the caller's job, because only the caller knows which values are the
   * last-saved ones.
   *
   * Failure follows `setApproval`, not `changeStatus`: the form still holds the
   * user's edits, so refetching would overwrite work that was never saved.
   * `useApi` has already surfaced the server's reason.
   */
  async function updateProfile(
    id: string,
    payload: UpdatePartnerProfilePayload,
  ): Promise<StoreResult<PartnerDetail>> {
    writesInFlight.value++
    error.value = null
    try {
      const api = useApi()
      const updated = await api.put<PartnerDetail>(PARTNER_ROUTES.update(id), { ...payload })
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to update partner'
      error.value = message
      return fail(message)
    }
    finally {
      writesInFlight.value--
    }
  }

  /**
   * Adds one bank account, from the Bank Accounts tab, without opening the form.
   *
   * There is no bank-account endpoint: accounts are part of the profile's FULL
   * REPLACE, so every other profile field is sent back as it stands. "As it
   * stands" means a FRESH READ, not `current` — the partner has no concurrency
   * token, and the copy on screen may predate someone else's save, which
   * resending it would silently undo. The re-read narrows that window to the
   * two requests; it does not close it.
   *
   * A failed re-read writes nothing. `useApi` has already surfaced either
   * failure, and `current` is left as it was.
   */
  async function addBankAccount(
    id: string,
    account: CreatePartnerBankAccount,
  ): Promise<StoreResult<PartnerDetail>> {
    let fresh: PartnerDetail
    try {
      fresh = await useApi().get<PartnerDetail>(PARTNER_ROUTES.get(id))
    }
    catch (e) {
      return fail(e instanceof Error ? e.message : 'Failed to load partner')
    }
    return updateProfile(id, buildProfilePayload(formStateFrom(fresh), [...fresh.bankAccounts, account]))
  }

  /**
   * Replaces the partner's COMPLIANCE — what we think of it: due diligence,
   * risk, red flags, program-area judgements and the recommendation.
   *
   * NOT the partner's assessment. That is its RATINGS and score, recorded one
   * judgement at a time through `usePartnerAssessmentStore` and never set by a
   * write on the partner itself.
   *
   * Disjoint from `updateProfile`; no field is written by both. Same full-replace
   * and same failure handling as above.
   */
  async function updateCompliance(
    id: string,
    payload: UpdateCompliancePayload,
  ): Promise<StoreResult<PartnerDetail>> {
    writesInFlight.value++
    error.value = null
    try {
      const api = useApi()
      const updated = await api.put<PartnerDetail>(PARTNER_ROUTES.compliance(id), { ...payload })
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to update partner compliance'
      error.value = message
      return fail(message)
    }
    finally {
      writesInFlight.value--
    }
  }

  /**
   * Designates the partner's primary contact — or clears it when `contactId` is
   * null (removing the designation, NOT deleting the contact). `PUT { contactId }`
   * returns the full partner, adopted wholesale — so the primary-contact card and
   * the roster marker (both derived from `current.primaryContact`) update from one
   * response with no separate roster fetch. Failure resyncs like `changeStatus`:
   * a rejection means the local view was stale.
   */
  async function setPrimaryContact(
    id: string,
    contactId: string | null,
  ): Promise<StoreResult<PartnerDetail>> {
    writesInFlight.value++
    error.value = null
    try {
      const api = useApi()
      const updated = await api.put<PartnerDetail>(PARTNER_ROUTES.setPrimaryContact(id), { contactId })
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to set primary contact'
      await fetchOne(id)
      error.value = message
      return fail(message)
    }
    finally {
      writesInFlight.value--
    }
  }


  /**
   * Replaces the tag set through its own endpoint — the details tags card. Never through `update`: that is a full
   * replace, so a card resending the whole partner would clear any field its copy got wrong. Leaves `loading` alone:
   * that flag means a READ, and the detail page drops to its spinner while it is set.
   */
  async function setTags(id: string, tagIds: string[]): Promise<StoreResult<PartnerDetail>> {
    writesInFlight.value++
    error.value = null
    try {
      const api = useApi()
      const updated = await api.put<PartnerDetail>(PARTNER_ROUTES.tags(id), { tagIds })
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to update the tags'
      error.value = message
      return fail(message)
    }
    finally {
      writesInFlight.value--
    }
  }

  return {
    current,
    loading,
    saving,
    error,
    notFound,
    fetchOne,
    refreshCurrent,
    create,
    changeStatus,
    setApproval,
    signMou,
    updateProfile,
    addBankAccount,
    updateCompliance,
    setPrimaryContact,
    setTags,
  }
})
