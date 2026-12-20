import { ASSESSMENT_CRITERIA_ROUTES } from '../constants/assessment-criteria-routes'
import type {
  AssessmentCriterion,
  CreateAssessmentCriterion,
  UpdateAssessmentCriterion,
} from '../types/assessment-criteria'
import type { CreateOutcome } from '../types/catalogue-admin'
import { ok, fail, type StoreResult } from '~~/layers/shared/types/store-result'

/**
 * Owns the assessment criteria of EVERY partner type at once — the accordion's
 * right pane, all panels together.
 *
 * A STORE OF ITS OWN, in `useCatalogueAdminStore`'s dialect rather than derived
 * from it. Generalising that store would put eleven shipped catalogues and three
 * test suites behind a new code path to save about forty lines, and the one
 * behaviour that had to differ sits at the centre of its diff — see `identity`.
 *
 * IT HOLDS ALL TYPES' ROWS, not one type's, because the screen is an accordion
 * rather than a table: a store scoped to the open panel would refetch on every
 * expand and would have nothing to show for the panels that are merely visible.
 *
 * NOTHING INVALIDATES THE DIRECTORY HERE, and that omission is deliberate rather
 * than missed: this catalogue is not part of `GET /api/srm/catalogues`, so no
 * `<select>` in the app holds a cached copy for a write to make stale.
 */
export const useAssessmentCriteriaStore = defineStore('assessmentCriteria', () => {
  const rows = ref<AssessmentCriterion[]>([])
  const loading = ref(false)
  const saving = ref(false)

  /**
   * Loads every criterion of every partner type, RETIRED ONES INCLUDED.
   *
   * Neither query parameter is sent. `partnerTypeId` would scope it to one
   * panel, and the accordion draws them all; `activeOnly` would hide the retired
   * rows, which are the reason an admin route exists rather than the directory —
   * and would leave nowhere to restore one from.
   */
  async function load() {
    loading.value = true
    try {
      const api = useApi()
      rows.value = await api.get<AssessmentCriterion[]>(ASSESSMENT_CRITERIA_ROUTES.list)
    }
    catch {
      // useApi already surfaced the error. An empty accordion beside its toast is
      // the honest state — nothing was loaded to keep.
      rows.value = []
    }
    finally {
      loading.value = false
    }
  }

  /**
   * How a row is IDENTIFIED for "did this one already exist".
   *
   * SCOPED TO THE PARENT, and this is the one line that could not be copied from
   * `useCatalogueAdminStore`. Keyed by name alone, adding "Communication" under
   * Government Agency while NGO already has one would find the name in `before`,
   * report it as skipped, and tell the administrator nothing happened — while
   * the server had just created the row.
   *
   * The server's own uniqueness is scoped the same way, so this mirrors it
   * rather than inventing a rule.
   */
  function identity(partnerTypeId: string, name: string): string {
    return `${partnerTypeId}:${name.trim().toLowerCase()}`
  }

  /**
   * Adds criteria to ONE partner type.
   *
   * The body is an array of names and the parent rides in the path. The endpoint
   * answers `201` with no body whether it inserted every row or none — a name
   * already present under this partner type is skipped silently, as are
   * duplicates within the payload.
   *
   * SO WHAT HAPPENED IS ESTABLISHED BY COMPARISON, not by the response: the rows
   * before the write against the rows after the reload that runs anyway. That
   * also survives a second administrator adding the same name between this
   * screen's load and its save, which de-duplicating the draft beforehand cannot.
   */
  async function create(
    partnerTypeId: string,
    payloads: CreateAssessmentCriterion[],
  ): Promise<StoreResult<CreateOutcome>> {
    if (!payloads.length) return fail('Nothing to add')

    const before = new Set(rows.value.map((r) => identity(r.partnerTypeId, r.name)))

    saving.value = true
    try {
      const api = useApi()
      await api.post(ASSESSMENT_CRITERIA_ROUTES.create(partnerTypeId), payloads)
      await load()

      // Read AFTER the reload: `rows` is now the server's answer.
      const after = new Set(rows.value.map((r) => identity(r.partnerTypeId, r.name)))
      const created: string[] = []
      const skipped: string[] = []
      for (const p of payloads) {
        const key = identity(partnerTypeId, p.name)
        if (before.has(key)) skipped.push(p.name)
        else if (after.has(key)) created.push(p.name)
        // Neither: the server refused it silently. Rare enough to leave out of
        // both counts rather than to guess at, and the refreshed list is honest.
      }
      return ok({ created, skipped })
    }
    catch (e) {
      // 400 when the partner type does not exist. useApi surfaced it.
      return fail(e instanceof Error ? e.message : 'Failed to add the criteria')
    }
    finally {
      saving.value = false
    }
  }

  /**
   * Replaces every editable field on one criterion.
   *
   * The caller builds the whole body including `isActive`, because the endpoint
   * replaces all of them — sending a name alone would retire the row.
   */
  async function update(id: string, payload: UpdateAssessmentCriterion): Promise<StoreResult<true>> {
    saving.value = true
    try {
      const api = useApi()
      await api.put(
        ASSESSMENT_CRITERIA_ROUTES.update(id),
        payload as unknown as Record<string, unknown>,
      )
      await load()
      return ok(true)
    }
    catch (e) {
      // 400 when the name is taken by another criterion UNDER THE SAME PARENT —
      // the same name under a different type is accepted. 404 when the id is
      // unknown. useApi surfaced whichever it was.
      return fail(e instanceof Error ? e.message : 'Failed to save the criterion')
    }
    finally {
      saving.value = false
    }
  }

  /**
   * Retires or restores a criterion.
   *
   * `update` with `isActive` flipped and the name sent unchanged, because the
   * endpoint replaces every field. There is no delete on this catalogue either.
   */
  function setActive(row: AssessmentCriterion, isActive: boolean): Promise<StoreResult<true>> {
    return update(row.id, { name: row.name, isActive })
  }

  /** Criteria of one partner type, in the order the server returned them. */
  function forType(partnerTypeId: string): AssessmentCriterion[] {
    return rows.value.filter((r) => r.partnerTypeId === partnerTypeId)
  }

  return { rows, loading, saving, load, create, update, setActive, forType, identity }
})
