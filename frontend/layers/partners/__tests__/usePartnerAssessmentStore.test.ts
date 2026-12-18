import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const delMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, del: delMock }))

import { usePartnerAssessmentStore } from '~~/layers/partners/stores/usePartnerAssessmentStore'
import { PARTNER_ASSESSMENT_ROUTES } from '~~/layers/partners/constants/partner-assessment-routes'
import type {
  PartnerAssessmentCriterionScore,
  PartnerAssessmentRating,
  PartnerAssessmentScore,
} from '~~/layers/partners/types/partner-assessment'

/** A catalogue reference as every read returns one. */
function ref(id: string, name: string) {
  return { id, name, code: null }
}

/** One row of the score: the criterion, plus this partner's standing on it. */
function entry(
  id: string,
  name: string,
  overrides: Partial<PartnerAssessmentCriterionScore> = {},
): PartnerAssessmentCriterionScore {
  return {
    criterion: ref(id, name),
    isRatable: true,
    averageScore: 4,
    ratingCount: 2,
    ...overrides,
  }
}

function score(overrides: Partial<PartnerAssessmentScore> = {}): PartnerAssessmentScore {
  return {
    partnerId: 'p1',
    overallScore: 4,
    ratedCriterionCount: 1,
    criteria: [entry('c1', 'Communication')],
    ...overrides,
  }
}

function rating(overrides: Partial<PartnerAssessmentRating> = {}): PartnerAssessmentRating {
  return {
    id: 'r1',
    partnerId: 'p1',
    criterion: ref('c1', 'Communication'),
    score: 4,
    comment: null,
    ratedBy: { id: 'u-me', name: 'Ana Silva' },
    createdOnUtc: '2026-01-01T00:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

function page(items: PartnerAssessmentRating[] = []) {
  // `page`, as the live response spells it — the written contract says
  // `pageNumber` and the wire disagrees. Nothing reads it either way.
  return { items, page: 1, pageSize: 5, totalCount: items.length, totalPages: 1 }
}

/** Routes both reads off one mock — they always go out as a pair. */
function wire(s: PartnerAssessmentScore | Error, ratings: PartnerAssessmentRating[] = []) {
  getMock.mockImplementation((url: string) =>
    url.includes('assessment-score')
      ? (s instanceof Error ? Promise.reject(s) : Promise.resolve(s))
      : Promise.resolve(page(ratings)),
  )
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  postMock.mockReset()
  delMock.mockReset()
  wire(score())
})

describe('usePartnerAssessmentStore', () => {
  it('loads the score and the history for one partner', async () => {
    wire(score(), [rating()])
    const store = usePartnerAssessmentStore()

    await store.load('p1')

    expect(getMock).toHaveBeenCalledWith(PARTNER_ASSESSMENT_ROUTES.score('p1'))
    expect(getMock).toHaveBeenCalledWith(
      PARTNER_ASSESSMENT_ROUTES.ratings('p1'),
      { pageNumber: 1, pageSize: 5 },
    )
    expect(store.score?.overallScore).toBe(4)
    expect(store.ratings).toHaveLength(1)
    expect(store.totalCount).toBe(1)
  })

  it('never reaches the catalogue', async () => {
    const store = usePartnerAssessmentStore()
    await store.load('p1')

    // The score returns the criteria WITH the figures behind partner
    // permissions, so an assessor needs no catalogue grant.
    const urls = getMock.mock.calls.map((c) => c[0] as string)
    expect(urls.some((u) => u.includes('/api/srm/catalogues'))).toBe(false)
  })

  it('keeps a retired criterion on the score and out of the form', async () => {
    wire(
      score({ criteria: [
        entry('c1', 'Communication'),
        entry('c-old', 'Legacy measure', { isRatable: false, averageScore: 2, ratingCount: 1 }),
      ] }),
      [rating({ criterion: ref('c-old', 'Legacy measure') })],
    )
    const store = usePartnerAssessmentStore()

    await store.load('p1')

    // The criteria list is a UNION of the type's active rows and every criterion
    // this partner has ratings for — so a retired one keeps its average, while
    // only the rateable ones reach the rating form.
    expect(store.score?.criteria).toHaveLength(2)
    expect(store.ratableCriteria.map((c) => c.criterion.id)).toEqual(['c1'])
  })

  it('issues both reads in parallel', async () => {
    const started: string[] = []
    let releaseScore: (v: unknown) => void = () => {}
    getMock.mockImplementation((url: string) => {
      started.push(url.includes('assessment-score') ? 'score' : 'ratings')
      if (url.includes('assessment-score')) {
        return new Promise((r) => { releaseScore = r })
      }
      return Promise.resolve(page())
    })

    const store = usePartnerAssessmentStore()
    const loading = store.load('p1')
    await Promise.resolve()

    // The history no longer waits on the score: a rating names its own
    // criterion, so there is nothing to join and nothing to sequence.
    expect(started).toEqual(['score', 'ratings'])

    releaseScore(score())
    await loading
  })

  it('discards a response for a partner the caller has left', async () => {
    const store = usePartnerAssessmentStore()

    // p1's score resolves slowly; p2's resolves at once.
    getMock.mockImplementation((url: string) => {
      if (url === PARTNER_ASSESSMENT_ROUTES.score('p1')) {
        return new Promise((r) => setTimeout(() => r(score({ overallScore: 1 })), 20))
      }
      if (url === PARTNER_ASSESSMENT_ROUTES.score('p2')) {
        return Promise.resolve(score({ partnerId: 'p2', overallScore: 5 }))
      }
      return Promise.resolve(page())
    })

    const first = store.load('p1')
    const second = store.load('p2')
    await Promise.all([first, second])
    await new Promise((r) => setTimeout(r, 30))

    // Without the token the slow answer lands last and shows the partner the
    // user navigated AWAY from, under the name of the one on screen.
    expect(store.score?.partnerId).toBe('p2')
    expect(store.score?.overallScore).toBe(5)
  })

  it('holds nothing from the previous partner when the score fails', async () => {
    const store = usePartnerAssessmentStore()
    await store.load('p1')
    expect(store.score).not.toBeNull()

    wire(new Error('boom'))
    await store.load('p2')

    // useApi already surfaced the reason; an empty panel is honest, where a
    // stale score under another partner's name would not be.
    expect(store.score).toBeNull()
    expect(store.loading).toBe(false)
  })

  it('sends a blank comment as null, not as an empty string', async () => {
    postMock.mockResolvedValue([rating()])
    const store = usePartnerAssessmentStore()
    await store.load('p1')

    await store.create([{ assessmentCriterionId: 'c1', score: 5, comment: '   ' }])

    expect(postMock).toHaveBeenCalledWith(PARTNER_ASSESSMENT_ROUTES.createRating('p1'), {
      ratings: [{
        assessmentCriterionId: 'c1',
        score: 5,
        // An empty string would claim the author chose to write nothing.
        comment: null,
      }],
    })
  })

  it('sends no author — the server takes it from the token', async () => {
    postMock.mockResolvedValue([rating()])
    const store = usePartnerAssessmentStore()
    await store.load('p1')

    await store.create([{ assessmentCriterionId: 'c1', score: 4 }])

    const body = postMock.mock.calls.at(-1)![1] as Record<string, unknown>
    for (const forbidden of ['ratedByUserId', 'ratedBy', 'partnerId']) {
      expect(body).not.toHaveProperty(forbidden)
    }
  })

  it('refetches after recording rather than computing a new average', async () => {
    postMock.mockResolvedValue([rating()])
    const store = usePartnerAssessmentStore()
    await store.load('p1')

    // The write recomputes the score server-side, inside its own transaction.
    wire(score({ overallScore: 4.5, ratedCriterionCount: 1 }), [rating(), rating({ id: 'r2' })])
    const res = await store.create([{ assessmentCriterionId: 'c1', score: 5 }])

    expect(res.isSuccess).toBe(true)
    expect(store.score?.overallScore).toBe(4.5)
    expect(store.ratings).toHaveLength(2)
  })

  it('retracts through the flat route and refetches rather than splicing', async () => {
    delMock.mockResolvedValue(undefined)
    const store = usePartnerAssessmentStore()
    await store.load('p1')

    wire(score({ overallScore: null, ratedCriterionCount: 0 }), [])
    const res = await store.retract('r1')

    // Flat: the rating's id is globally unique, so repeating the partner would
    // only let path and record disagree.
    expect(delMock).toHaveBeenCalledWith('/api/assessment-ratings/r1')
    expect(res.isSuccess).toBe(true)
    // The figure moved because the server recomputed it, not because this
    // client removed a row from a list it holds.
    expect(store.score?.overallScore).toBeNull()
    expect(store.ratings).toHaveLength(0)
  })

  it('keeps the draft alive when a write is refused', async () => {
    postMock.mockRejectedValue(new Error('Comment is required'))
    const store = usePartnerAssessmentStore()
    await store.load('p1')

    const res = await store.create([{ assessmentCriterionId: 'c1', score: 2 }])

    expect(res.isSuccess).toBe(false)
    expect(store.saving).toBe(false)
    // Nothing was refetched, so the panel still shows what it showed.
    expect(store.score?.overallScore).toBe(4)
  })

  it('pages the history without refetching the score', async () => {
    wire(score(), [rating()])
    const store = usePartnerAssessmentStore()
    await store.load('p1')
    const scoreCalls = getMock.mock.calls.filter((c) => String(c[0]).includes('assessment-score')).length

    await store.setPage({ page: 1 })

    expect(store.pageNumber).toBe(2)
    expect(getMock).toHaveBeenLastCalledWith(
      PARTNER_ASSESSMENT_ROUTES.ratings('p1'),
      { pageNumber: 2, pageSize: 5 },
    )
    // The score does not change with the page.
    expect(getMock.mock.calls.filter((c) => String(c[0]).includes('assessment-score')))
      .toHaveLength(scoreCalls)
  })

  it('refuses to write with no partner selected', async () => {
    const store = usePartnerAssessmentStore()

    const res = await store.create([{ assessmentCriterionId: 'c1', score: 4 }])

    expect(res.isSuccess).toBe(false)
    expect(postMock).not.toHaveBeenCalled()
  })

  describe('defineCriteria', () => {
    it('adds criteria under the partner TYPE and refetches the score', async () => {
      const store = usePartnerAssessmentStore()
      wire(score({ criteria: [] }))
      await store.load('p1')
      postMock.mockResolvedValue(undefined)
      wire(score({ criteria: [entry('c1', 'Communication'), entry('c2', 'Governance')] }))

      const res = await store.defineCriteria('t-ngo', ['Communication', 'Governance'])

      expect(postMock).toHaveBeenCalledWith(
        '/api/srm/catalogues/partner-types/t-ngo/assessment-criteria',
        [{ name: 'Communication' }, { name: 'Governance' }],
      )
      expect(store.score?.criteria).toHaveLength(2)
      expect(res.isSuccess && res.data).toEqual({ added: ['Communication', 'Governance'], notAdded: [] })
    })

    it('reports a name the refreshed score does not offer as not added', async () => {
      // The endpoint answers 201 whatever it skipped — a name already under the
      // type, retired or not. The score is the only read this tab holds, so it
      // is what decides; a retired criterion never reaches the rating form.
      const store = usePartnerAssessmentStore()
      await store.load('p1')
      postMock.mockResolvedValue(undefined)
      wire(score({ criteria: [entry('c1', 'Communication'), entry('c9', 'Legacy', { isRatable: false })] }))

      const res = await store.defineCriteria('t-ngo', ['communication', 'Legacy'])

      expect(res.isSuccess && res.data).toEqual({ added: ['communication'], notAdded: ['Legacy'] })
    })

    it('never reads the catalogue to find out', async () => {
      const store = usePartnerAssessmentStore()
      await store.load('p1')
      postMock.mockResolvedValue(undefined)

      await store.defineCriteria('t-ngo', ['Communication'])

      expect(getMock.mock.calls.some((c) => String(c[0]).includes('/api/srm/catalogues'))).toBe(false)
    })

    it('fails without refetching when the write is refused', async () => {
      const store = usePartnerAssessmentStore()
      await store.load('p1')
      const reads = getMock.mock.calls.length
      postMock.mockRejectedValue(new Error('No such partner type'))

      const res = await store.defineCriteria('t-ngo', ['Communication'])

      expect(res.isSuccess).toBe(false)
      expect(getMock.mock.calls.length).toBe(reads)
    })
  })
})
