import { CONTACT_ROUTES } from '../constants/contact-routes'
import type { ContactDetail, CreateContactPayload, UpdateContactPayload } from '../types/contact'
import { ok, fail, type StoreResult } from '~~/layers/shared/types/store-result'
import type { ProblemDetails } from '~/types'
import { isNotFound } from '~~/layers/shared/utils/httpStatus'

/**
 * Owns the state of a SINGLE contact — the `/contacts/:id` detail page. Calls
 * `useApi()` directly (no repository seam); `fetchOne` degrades to a null
 * entity on failure so the page can show a not-found state.
 *
 * This is the third contact store, each with a distinct query model:
 *   - `useContactStore`       — one contact by id (this file)
 *   - `useContactsStore`      — a partner's roster panel (fixed page size 5)
 *   - `useContactsListStore`  — the global list (search + isActive + paging)
 * They do not overlap; the same split Partners makes between its single and
 * list stores.
 *
 * `setActive` wires the Change Status control. Edit is not wired yet; when it
 * is, this store gains `update(id, payload)` (→ `PUT /api/contacts/{id}`),
 * following `usePartnerStore.updateProfile`.
 */
export const useContactStore = defineStore('contact', () => {
  const current = ref<ContactDetail | null>(null)
  const loading = ref(false)
  const error = ref<string | null>(null)
  /** `fetchOne` failed because the contact is not there for this user (404/403), not because the read failed. */
  const notFound = ref(false)

  async function fetchOne(id: string) {
    loading.value = true
    error.value = null
    notFound.value = false
    current.value = null
    try {
      const api = useApi()
      current.value = await api.get<ContactDetail>(CONTACT_ROUTES.get(id))
    }
    catch (e) {
      // useApi already surfaced a toast; record the message so the page can show
      // a not-found state. Do not rethrow — `current` stays null.
      error.value = e instanceof Error ? e.message : 'Failed to load contact'
      notFound.value = isNotFound(e)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Creates one or more contacts via `POST /api/contacts`, sending the batch
   * envelope the endpoint expects: `{ contacts: payloads }`. All-or-nothing on
   * the server — either every entry is created or none is. A single-contact
   * caller (the page form) just sends a one-element array; there is no
   * separate singular overload.
   *
   * Returns the full list the server created, in the same order as
   * `payloads`. `current` is NOT adopted from it: with a list there is no
   * "the" contact to hold, and nothing here depends on it — the modal emits
   * its own `created` event and the page form navigates using the response
   * directly.
   *
   * On a validation failure the server names the offending entry by index —
   * `Contacts[1].Email` — inside `ProblemDetails.errors`. That dictionary
   * rides along on the failure result as `errors` (see `StoreResult`) so a
   * caller with several rows on screen (the modal) can put the message on the
   * row that caused it. `useApi` has already toasted its own summary of the
   * same failure by the time this catch runs; that toast and this dictionary
   * are two views of one error, not a duplicate report.
   */
  async function create(payloads: CreateContactPayload[]): Promise<StoreResult<ContactDetail[]>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const created = await api.post<ContactDetail[]>(
        CONTACT_ROUTES.create,
        { contacts: payloads },
      )
      return ok(created)
    }
    catch (e) {
      const problem = (e as { data?: ProblemDetails } | undefined)?.data
      const message = problem?.detail ?? problem?.title
        ?? (e instanceof Error ? e.message : 'Failed to create contacts')
      error.value = message
      return fail(message, problem?.errors)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Updates a contact via `PUT /api/contacts/{id}` — a FULL REPLACE. Success
   * returns the full updated contact, adopted wholesale. Failure mirrors
   * `usePartnerStore.updateProfile`: `current` is left as it was, because the
   * form still holds the user's unsaved edits — refetching would destroy them.
   */
  async function update(id: string, payload: UpdateContactPayload): Promise<StoreResult<ContactDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const updated = await api.put<ContactDetail>(
        CONTACT_ROUTES.update(id),
        payload as unknown as Record<string, unknown>,
      )
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to update contact'
      error.value = message
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Detaches a contact from its partner.
   *
   * There is no dedicated unlink endpoint, so this rides the profile PUT with
   * `partnerId: null`. That PUT is a FULL REPLACE, and a contact LIST row does
   * NOT carry `whatsapp`, `emergencyContact`, `languages`, `additionalEmails` or
   * `additionalPhones` — building the payload from a row would silently CLEAR
   * all five. So the detail is fetched first and echoed back with only the
   * partner link dropped.
   *
   * The GET is deliberately on demand rather than fattening the list response
   * for every row: only the rare, deliberate unlink pays for it. The two calls
   * are sequential by dependency (the PUT needs the detail), not an avoidable
   * waterfall.
   */
  async function unlinkFromPartner(id: string): Promise<StoreResult<ContactDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const d = await api.get<ContactDetail>(CONTACT_ROUTES.get(id))
      return await update(id, {
        name: d.name,
        // `.id`, not the reference. This echoed `d.city` straight back while
        // the field was a string; once it became a catalogue row the object was
        // truthy, serialised whole, and defeated the entire read-then-echo the
        // note above performs — the PUT 400'd before any preserved field
        // mattered.
        // Nulls travel as nulls. The empty strings these two used to send were not defensive — `''` is not a
        // Guid and is not an enum code, so the PUT 400'd instead of preserving the field.
        cityId: d.city?.id ?? null,
        countryId: d.country?.id ?? null,
        contactType: d.contactType?.id ?? null,
        email: d.email ?? '',
        phone: d.phone ?? '',
        preferredChannel: d.preferredChannel?.id ?? null,
        jobTitle: d.jobTitle,
        whatsapp: d.whatsapp,
        emergencyContact: d.emergencyContact,
        languageIds: d.languages.map((l) => l.id),
        additionalEmails: d.additionalEmails,
        additionalPhones: d.additionalPhones,
        // Echoed like the rest: the PUT replaces the tags too, so leaving them out would clear them.
        tagIds: d.tags.map((t) => t.id),
        // The point of the whole call.
        partnerId: null,
      })
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to unlink contact'
      error.value = message
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Activates or deactivates the contact via `POST /api/contacts/{id}/active`.
   *
   * Success returns 200 with the full contact, adopted wholesale — a local
   * `isActive` patch would miss the audit columns the server touches. Failure
   * mirrors `usePartnerStore.setApproval`, NOT `changeStatus`: the toggle derives
   * its one action from `current.isActive` itself, so a failed request leaves a
   * control that is still correct — nothing to resync.
   */
  async function setActive(id: string, isActive: boolean): Promise<StoreResult<ContactDetail>> {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const updated = await api.post<ContactDetail>(CONTACT_ROUTES.setActive(id), { isActive })
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      // useApi already toasted the server's explanation; nothing changed, so
      // leave `current` as it was.
      const message = e instanceof Error ? e.message : 'Failed to change contact status'
      error.value = message
      return fail(message)
    }
    finally {
      loading.value = false
    }
  }


  /**
   * Replaces the tag set through its own endpoint — the details tags card. Never through `update`: that is a full
   * replace, so a card resending the whole contact would clear any field its copy got wrong. Leaves `loading` alone:
   * that flag means a READ, and the detail page drops to its spinner while it is set.
   */
  async function setTags(id: string, tagIds: string[]): Promise<StoreResult<ContactDetail>> {
    error.value = null
    try {
      const api = useApi()
      const updated = await api.put<ContactDetail>(CONTACT_ROUTES.tags(id), { tagIds })
      current.value = updated
      return ok(updated)
    }
    catch (e) {
      const message = e instanceof Error ? e.message : 'Failed to update the tags'
      error.value = message
      return fail(message)
    }
  }

  return { current, loading, error, notFound, fetchOne, create, update, unlinkFromPartner, setActive, setTags }
})
