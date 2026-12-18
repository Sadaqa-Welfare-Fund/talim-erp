import { CITY_ROUTES } from '../constants/city-routes'
import { CATALOGUE_ROUTES } from '../constants/catalogue-routes'
import { curatedByKey } from '../constants/catalogue-registry'
import { fullReplaceBody } from '../utils/full-replace-body'
import type {
  CatalogueRow,
  CreateCatalogueRow,
  CreateOutcome,
  UpdateCatalogueRow,
} from '../types/catalogue-admin'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import type { CatalogueKey } from '~~/layers/shared/types/catalogue'
import { ok, fail, type StoreResult } from '~~/layers/shared/types/store-result'

/**
 * Owns ONE catalogue's rows at a time — the curation screen's right pane.
 *
 * SEPARATE FROM `useCataloguesStore`, which is not an alternative but a
 * different thing: that one caches the DIRECTORY (active rows, `{ id, name,
 * code }`, a permission everyone holds) and fills every `<select>` in the app.
 * This one calls the ADMIN routes, which carry `isActive`, the audit stamps and
 * the retired rows the directory omits.
 *
 * EVERY WRITE INVALIDATES THE DIRECTORY, and that is the point of this store
 * rather than a detail of it. See `touchDirectory`.
 */
export const useCatalogueAdminStore = defineStore('catalogueAdmin', () => {
  const rows = ref<CatalogueRow[]>([])
  const loading = ref(false)
  const saving = ref(false)
  /** Which catalogue is in view — kept so a write can address the same one. */
  const current = ref<CatalogueKey | null>(null)

  /**
   * Guards against out-of-order responses. Switching catalogues in the rail
   * fires a new request before the previous one lands; without this a slow
   * response for the catalogue you left would overwrite the one you are looking
   * at, and the rail's selection and the table's contents would disagree.
   */
  let requestToken = 0

  /**
   * Drop this catalogue from the directory cache, so the next `<select>` that
   * needs it refetches.
   *
   * THIS IS WHY THE STORE EXISTS IN THIS SHAPE. The directory caches in memory
   * and de-duplicates in-flight requests — right for filling twenty pickers with
   * one call, and it means the cache never learns that a catalogue changed.
   *
   * Without this, retiring "Sudan" here leaves Sudan on the partner form until
   * the page is reloaded: silent, and indistinguishable from a backend fault.
   *
   * Only the key that changed. Dropping the whole cache would refetch twenty
   * catalogues because one tag was renamed.
   */
  /**
   * The chosen parent, for a PARENTED catalogue. Null for the eleven flat ones,
   * and null for a parented one nobody has scoped yet — which is a state the
   * screen has to render rather than a request it can make: the admin list
   * answers 400 without it.
   */
  const parentId = ref<string | null>(null)

  function touchDirectory(key: CatalogueKey) {
    useCataloguesStore().invalidate(key)
  }

  /**
   * Loads one catalogue's rows, RETIRED ONES INCLUDED.
   *
   * `activeOnly` is never sent: the retired rows are what this screen is for,
   * and hiding them is a toggle in the table rather than a different request.
   */
  async function loadFor(key: CatalogueKey) {
    const entry = curatedByKey(key)
    if (!entry) return

    const token = ++requestToken
    current.value = key
    // Cleared rather than left in place: these belong to the catalogue being
    // left, and showing them under the new name would be worse than a spinner.
    rows.value = []

    // A parented catalogue with no parent chosen is NOT an empty catalogue and
    // NOT a request to make: the admin list answers 400 without its parent.
    // Returning here leaves the screen to say so.
    if (entry.parent && !parentId.value) {
      loading.value = false
      return
    }

    loading.value = true
    try {
      const api = useApi()
      const list = await api.get<CatalogueRow[]>(
        entry.parent
          ? CITY_ROUTES.list(parentId.value!)
          : CATALOGUE_ROUTES.list(entry.route),
      )
      if (token !== requestToken) return
      rows.value = list
    }
    catch {
      // useApi already surfaced the error; an empty table plus its toast is the
      // honest state, since nothing was loaded to keep.
    }
    finally {
      if (token === requestToken) loading.value = false
    }
  }

  /** Reload whatever is in view, after a write. */
  function reload() {
    return current.value ? loadFor(current.value) : Promise.resolve()
  }

  /**
   * How a row is IDENTIFIED for the purpose of "did this one already exist".
   *
   * The code where the shape has one, the name otherwise — and the difference
   * matters in exactly one place. Currencies alone carry no unique index on the
   * name: two may both be called "Dollar" under different codes. Keyed by name,
   * adding the second would be reported as skipped when the server had in fact
   * created it. The same asymmetry `nameIsUnique` records, met from the other
   * side.
   */
  function identity(row: { name: string, code?: string | null }): string {
    return (row.code || row.name).trim().toLowerCase()
  }

  /**
   * Adds one row or many.
   *
   * THE BODY HAS ALWAYS BEEN AN ARRAY — single add was an array of one. The
   * endpoint is idempotent: a name or code that already exists is skipped,
   * case-insensitively, as are duplicates within the payload itself.
   *
   * IT ANSWERS `201` WITH NO BODY, so what happened cannot be read from the
   * response. It is established instead by comparing the rows held before the
   * write with the rows that come back from the reload — which runs on every
   * write anyway, so the comparison costs nothing but its ordering: the caller's
   * confirmation has to wait for the refresh rather than the response.
   *
   * Counting the draft instead would claim insertions the server never made.
   */
  async function create(payloads: CreateCatalogueRow[]): Promise<StoreResult<CreateOutcome>> {
    const entry = current.value ? curatedByKey(current.value) : undefined
    if (!entry) return fail('No catalogue is selected')
    if (!payloads.length) return fail('Nothing to add')

    const before = new Set(rows.value.map(identity))

    saving.value = true
    try {
      const api = useApi()
      // Nested under the parent for a parented catalogue: the country is a
      // PATH segment on create and a QUERY parameter on the list, which is the
      // asymmetry `CITY_ROUTES` exists to keep straight.
      await api.post(
        entry.parent
          ? CITY_ROUTES.create(parentId.value!)
          : CATALOGUE_ROUTES.create(entry.route),
        payloads,
      )
      touchDirectory(entry.key)
      await reload()

      // Read AFTER the reload: `rows` is now the server's answer.
      const after = new Set(rows.value.map(identity))
      const created: string[] = []
      const skipped: string[] = []
      for (const p of payloads) {
        const key = identity(p)
        if (before.has(key)) skipped.push(p.name)
        else if (after.has(key)) created.push(p.name)
        // Neither: the server refused it silently. Rare enough to leave out of
        // both counts rather than to guess at, and the refreshed list is honest.
      }
      return ok({ created, skipped })
    }
    catch (e) {
      return fail(e instanceof Error ? e.message : 'Failed to add the rows')
    }
    finally {
      saving.value = false
    }
  }

  /**
   * Replaces every editable field on a row.
   *
   * The caller builds the whole body, including `isActive`, because the endpoint
   * replaces all of them — omitting a description clears it.
   */
  async function update(id: string, payload: UpdateCatalogueRow): Promise<StoreResult<true>> {
    const entry = current.value ? curatedByKey(current.value) : undefined
    if (!entry) return fail('No catalogue is selected')

    saving.value = true
    try {
      const api = useApi()
      await api.put(
        CATALOGUE_ROUTES.update(entry.route, id),
        payload as unknown as Record<string, unknown>,
      )
      touchDirectory(entry.key)
      await reload()
      return ok(true)
    }
    catch (e) {
      // 400 when the name or code is taken by ANOTHER row; 404 when the id is
      // unknown. useApi surfaced whichever it was.
      return fail(e instanceof Error ? e.message : 'Failed to save the row')
    }
    finally {
      saving.value = false
    }
  }

  /**
   * Retires or restores a row.
   *
   * NOT A DELETE, and not a different endpoint: it is `update` with `isActive`
   * flipped and every other field sent unchanged, because the endpoint replaces
   * all of them. Sending only `isActive` would clear the name.
   *
   * A row in use is refused by a foreign key. Nothing in the contract reports
   * usage in advance, so the refusal IS the answer — surfaced, with the row left
   * as it was.
   */
  function setActive(row: CatalogueRow, isActive: boolean): Promise<StoreResult<true>> {
    return update(row.id, fullReplaceBody(row, isActive))
  }

  /**
   * Scopes a parented catalogue to a parent, and reloads.
   *
   * Clearing it empties the table rather than falling back to every row: an
   * unscoped list is the one thing this endpoint refuses.
   */
  function setParent(id: string | null) {
    parentId.value = id
    rows.value = []
    return current.value ? loadFor(current.value) : Promise.resolve()
  }

  return {
    rows,
    loading,
    saving,
    current,
    parentId,
    loadFor,
    setParent,
    reload,
    create,
    update,
    setActive,
  }
})
