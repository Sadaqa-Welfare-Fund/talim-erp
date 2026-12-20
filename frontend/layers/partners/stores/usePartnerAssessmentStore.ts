import { PARTNER_ASSESSMENT_ROUTES } from '../constants/partner-assessment-routes'
import type {
  CreatePartnerAssessmentRating,
  PartnerAssessmentRating,
  PartnerAssessmentRatingsPage,
  PartnerAssessmentScore,
} from '../types/partner-assessment'
import { ok, fail, type StoreResult } from '~~/layers/shared/types/store-result'
import { ASSESSMENT_CRITERIA_ROUTES } from '~~/layers/catalogues/constants/assessment-criteria-routes'

/**
 * Fixed, not a default — there is no control to change it. Every embedded panel
 * in the app shows five at a time via `AppPaginator`.
 */
const PAGE_SIZE = 5

/**
 * Owns ONE partner's assessment: the score that opens the tab, the ratings
 * recorded against it, and the two writes.
 *
 * TWO READS IN ONE STORE, where notes and tasks each keep a store per surface.
 * They are not two surfaces here — they are one screen, and every write
 * refetches BOTH: recording or retracting recomputes the score inside its own
 * transaction, so a history reloaded without its score would sit under a stale
 * figure it had itself just changed.
 *
 * THEY GO OUT IN PARALLEL. They once could not: a rating carried a bare
 * criterion id and the history read its names off the score's `criteria`, so the
 * score had to land first. The rating names its own criterion now, the join is
 * gone, and the tab opens in one round trip instead of two.
 *
 * NEITHER READ IS OPTIMISTIC. Averages are computed server-side, from history
 * this client has not got, so nothing here recomputes a figure locally after a
 * write. The refetch is not a cache invalidation, it is the only source.
 */
export const usePartnerAssessmentStore = defineStore('partnerAssessment', () => {
  // ── Score ─────────────────────────────────────────────────────────────────
  const score = ref<PartnerAssessmentScore | null>(null)
  const loading = ref(false)

  // ── Ratings ───────────────────────────────────────────────────────────────
  const ratings = ref<PartnerAssessmentRating[]>([])
  const ratingsLoading = ref(false)
  const pageNumber = ref(1)
  const totalCount = ref(0)
  const totalPages = ref(0)

  const saving = ref(false)

  /** Which partner is on screen — kept so a write can address the same one. */
  const partnerId = ref<string | null>(null)

  /**
   * Guards against out-of-order responses, carried over from the panel store
   * this one replaces. Moving between partners remounts the tab and fires a new
   * request before the previous lands; without this, a slow answer for the
   * partner you left overwrites the one you are looking at.
   *
   * ONE TOKEN FOR BOTH READS. They are always issued as a pair against the same
   * partner, so a second token could only ever disagree with this one by
   * describing a state the screen never has.
   */
  let requestToken = 0

  /** The criteria a rating may still be recorded against — what the form offers. */
  const ratableCriteria = computed(() => (score.value?.criteria ?? []).filter((c) => c.isRatable))

  async function loadScore(token: number) {
    loading.value = true
    try {
      const api = useApi()
      const next = await api.get<PartnerAssessmentScore>(
        PARTNER_ASSESSMENT_ROUTES.score(partnerId.value!),
      )
      // Checked BEFORE the write. Assigning first and returning after would let
      // a stale response land, which is the exact thing the token prevents.
      if (token !== requestToken) return
      score.value = next
    }
    catch {
      // useApi already surfaced it. An empty panel beside its toast is honest —
      // nothing was loaded to keep, and the previous partner's score is worse
      // than nothing under this partner's name.
      if (token === requestToken) score.value = null
    }
    finally {
      if (token === requestToken) loading.value = false
    }
  }

  async function loadRatings(token: number) {
    ratingsLoading.value = true
    try {
      const api = useApi()
      const page = await api.get<PartnerAssessmentRatingsPage>(
        PARTNER_ASSESSMENT_ROUTES.ratings(partnerId.value!),
        { pageNumber: pageNumber.value, pageSize: PAGE_SIZE },
      )
      if (token !== requestToken) return
      ratings.value = page.items
      // The page number is NOT read back, unlike every other panel store in
      // this app — not because this envelope differs (it does not; the contract
      // spells it `page` here as everywhere), but because this store already
      // knows which page it asked for.
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch {
      if (token === requestToken) ratings.value = []
    }
    finally {
      if (token === requestToken) ratingsLoading.value = false
    }
  }

  /**
   * Opens the tab for one partner. Both reads go out under one token, TOGETHER —
   * neither needs the other's answer, so the tab costs one round trip.
   */
  async function load(id: string) {
    const token = ++requestToken
    partnerId.value = id
    pageNumber.value = 1
    // Cleared rather than left in place: these belong to the partner being left.
    score.value = null
    ratings.value = []
    totalCount.value = 0
    totalPages.value = 0

    await Promise.all([loadScore(token), loadRatings(token)])
  }

  /** Refetches both halves for the partner on screen, back to the first page. */
  async function refresh() {
    if (!partnerId.value) return
    const token = ++requestToken
    pageNumber.value = 1
    await Promise.all([loadScore(token), loadRatings(token)])
  }

  /** Moves within the history. The score does not change with the page. */
  function setPage({ page }: { page: number }) {
    // The paginator is zero-based; the API is one-based. Page size is fixed, so
    // the event's `rows` is NOT read — that omission is what makes an arbitrary
    // page size unreachable from the UI.
    pageNumber.value = page + 1
    return loadRatings(++requestToken)
  }

  function reset() {
    requestToken++
    partnerId.value = null
    score.value = null
    ratings.value = []
    loading.value = false
    ratingsLoading.value = false
    pageNumber.value = 1
    totalCount.value = 0
    totalPages.value = 0
  }

  /**
   * Records a SUBMISSION — one or more ratings, in one request — then refetches.
   *
   * A BATCH EVEN FOR ONE. The endpoint takes `{ ratings: [...] }` and answers
   * with an array in submitted order; the single-object shape it used to take is
   * refused. Callers pass an array of one rather than a bare rating.
   *
   * THE AUTHOR IS NOT SENT. The server takes it from the token — the same source
   * it compares against when deciding who may retract — so there is nothing here
   * to pass, and no way for this store to attribute a rating to anyone else.
   *
   * A blank comment is transmitted as `null`, not as `""`: the server stores it
   * as absent either way, and an empty string would claim the author chose to
   * write nothing.
   *
   * ATOMIC. One invalid entry rejects the whole submission and writes nothing —
   * including the entries that were fine. So a failure here has cost the caller
   * everything it was holding, which is why the form validates before it calls
   * rather than letting the server answer.
   */
  async function create(
    ratings: CreatePartnerAssessmentRating[],
  ): Promise<StoreResult<PartnerAssessmentRating[]>> {
    const id = partnerId.value
    if (!id) return fail('No partner is selected')

    saving.value = true
    try {
      const api = useApi()
      const created = await api.post<PartnerAssessmentRating[]>(
        PARTNER_ASSESSMENT_ROUTES.createRating(id),
        {
          ratings: ratings.map((r) => {
            const comment = r.comment?.trim()
            return {
              assessmentCriterionId: r.assessmentCriterionId,
              score: r.score,
              comment: comment ? comment : null,
            }
          }),
        },
      )
      // Refetched, never patched in. The criteria's averages and the overall
      // figure all moved, and none can be derived from the rows just written —
      // this client does not hold the history they are computed over.
      //
      // ONCE FOR THE WHOLE SUBMISSION. The single-criterion form this replaced
      // argued a batch was impossible partly because "the overall figure would
      // move N times while the user watched"; one transaction is what removed
      // that, and this is the line where it shows.
      await refresh()
      return ok(created)
    }
    catch (e) {
      // useApi already surfaced the reason; the form keeps its draft — and the
      // draft is now the whole sheet, so keeping it matters more than it did.
      return fail(e instanceof Error ? e.message : 'Failed to record the assessments')
    }
    finally {
      saving.value = false
    }
  }

  /**
   * Adds criteria to the partner's TYPE from this tab, then refetches.
   *
   * A catalogue write, behind `srm:catalogues.manage` — the caller gates the
   * control on it. It writes to the catalogue but NEVER READS IT: the score this
   * tab already holds lists the type's criteria, and the catalogue's own list
   * sits behind a permission an assessor need not hold.
   *
   * WHAT LANDED IS DECIDED BY THE REFRESHED SCORE. The endpoint answers `201`
   * with no body whatever it skipped — a name already under the type, retired
   * or not. A name the score now offers as ratable was added; any other is
   * reported as not added, which on an empty tab means a retired criterion of
   * that name, restorable only in the catalogue.
   */
  async function defineCriteria(
    partnerTypeId: string,
    names: string[],
  ): Promise<StoreResult<{ added: string[], notAdded: string[] }>> {
    saving.value = true
    try {
      await useApi().post(
        ASSESSMENT_CRITERIA_ROUTES.create(partnerTypeId),
        names.map((name) => ({ name })),
      )
    }
    catch (e) {
      // useApi surfaced the reason; nothing moved, so nothing is refetched.
      return fail(e instanceof Error ? e.message : 'Failed to add the criteria')
    }
    finally {
      saving.value = false
    }

    await refresh()
    const offered = new Set(ratableCriteria.value.map((c) => c.criterion.name.trim().toLowerCase()))
    const added = names.filter((n) => offered.has(n.trim().toLowerCase()))
    const notAdded = names.filter((n) => !offered.has(n.trim().toLowerCase()))
    return ok({ added, notAdded })
  }

  /**
   * Retracts a rating and refetches. Author-only server-side; the control that
   * calls this is only offered on the caller's own ratings, so the 403 path
   * should not be reachable from the UI.
   *
   * There is no update to pair with this. A rating is corrected by retracting it
   * and recording another, which is what keeps an average over the history
   * reproducible.
   */
  async function retract(ratingId: string): Promise<StoreResult<true>> {
    saving.value = true
    try {
      const api = useApi()
      await api.del(PARTNER_ASSESSMENT_ROUTES.retractRating(ratingId))
      await refresh()
      return ok(true)
    }
    catch (e) {
      return fail(e instanceof Error ? e.message : 'Failed to retract the assessment')
    }
    finally {
      saving.value = false
    }
  }

  return {
    score,
    loading,
    ratings,
    ratingsLoading,
    pageNumber,
    totalCount,
    totalPages,
    saving,
    partnerId,
    ratableCriteria,
    pageSize: PAGE_SIZE,
    load,
    refresh,
    setPage,
    reset,
    create,
    defineCriteria,
    retract,
  }
})
