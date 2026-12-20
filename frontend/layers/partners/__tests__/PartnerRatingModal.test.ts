// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()` — which in this
// nuxt-environment sandbox never settles, hanging the whole file's
// `beforeAll` (see UserMenu.test.ts for the same fix). This component has
// nothing to do with auth; this just clears the runway so its own tests can
// mount at all.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, del: vi.fn() }))

const successToast = vi.hoisted(() => vi.fn())
mockNuxtImport('useAppToast', () => () => ({
  success: successToast,
  error: vi.fn(),
  info: vi.fn(),
  warn: vi.fn(),
}))

import PartnerRatingModal from '~~/layers/partners/components/PartnerRatingModal.vue'
import { usePartnerAssessmentStore } from '~~/layers/partners/stores/usePartnerAssessmentStore'
import { PARTNER_ASSESSMENT_ROUTES } from '~~/layers/partners/constants/partner-assessment-routes'
import type { PartnerAssessmentCriterionScore } from '~~/layers/partners/types/partner-assessment'

function criterion(
  overrides: Partial<PartnerAssessmentCriterionScore> & { id?: string, name?: string } = {},
): PartnerAssessmentCriterionScore {
  const { id = 'c1', name = 'Communication', ...rest } = overrides
  return {
    criterion: { id, name, code: null },
    isRatable: true,
    averageScore: 4,
    ratingCount: 2,
    ...rest,
  }
}

/**
 * The sheet reads the store's rateable criteria, so the store is loaded first —
 * exactly as the panel leaves it when the modal opens.
 */
async function mountModal(criteria: PartnerAssessmentCriterionScore[] = [criterion()]) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = usePartnerAssessmentStore()

  getMock.mockImplementation((url: string) =>
    url.includes('assessment-score')
      ? Promise.resolve({ partnerId: 'p1', overallScore: 4, ratedCriterionCount: 1, criteria })
      : Promise.resolve({ items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 1 }),
  )
  await store.load('p1')

  const wrapper = await mountSuspended(PartnerRatingModal, {
    props: { visible: true },
    global: { plugins: [pinia] },
    attachTo: document.body,
  })
  await settle()
  return { wrapper, store }
}

/** The dialog teleports; assertions read the document, not the wrapper. */
const dialogText = () => document.body.textContent ?? ''

/**
 * The score control for ONE row, addressed by its aria-label — the sheet renders
 * a five-way control per criterion, so a document-wide search for "4" would find
 * whichever row happened to render first.
 */
function scoreButton(criterionName: string, value: number): HTMLElement | undefined {
  const group = [...document.querySelectorAll<HTMLElement>('[aria-label]')]
    .find((el) => el.getAttribute('aria-label') === `Score for ${criterionName}`)
  return [...(group?.querySelectorAll<HTMLElement>('button') ?? [])]
    .find((el) => el.textContent?.trim() === String(value))
}

function textareaFor(criterionName: string): HTMLTextAreaElement | undefined {
  const row = [...document.querySelectorAll<HTMLElement>('.rounded-lg')]
    .find((el) => el.textContent?.includes(criterionName))
  return row?.querySelector<HTMLTextAreaElement>('textarea') ?? undefined
}

function submitButton(): HTMLButtonElement | undefined {
  return [...document.querySelectorAll<HTMLButtonElement>('button')]
    .find((el) => /Record \d+ assessments|Record assessment/.test(el.textContent ?? ''))
}

async function type(el: HTMLTextAreaElement, value: string) {
  el.value = value
  el.dispatchEvent(new Event('input'))
  await settle()
}

const settle = () => new Promise((r) => setTimeout(r, 0))

/** The `ratings` array of the last POST. */
function submitted(): { assessmentCriterionId: string, score: number, comment: string | null }[] {
  const body = postMock.mock.calls.at(-1)![1] as {
    ratings: { assessmentCriterionId: string, score: number, comment: string | null }[]
  }
  return body.ratings
}

beforeEach(() => {
  document.body.innerHTML = ''
  getMock.mockReset()
  postMock.mockReset()
  postMock.mockResolvedValue([{ id: 'r1' }])
  successToast.mockReset()
})

describe('PartnerRatingModal', () => {
  it('lists only the criteria a POST would be accepted against', async () => {
    await mountModal([
      criterion({ id: 'c1', name: 'Communication', isRatable: true }),
      criterion({ id: 'c2', name: 'Distribution', isRatable: true }),
      criterion({ id: 'c-old', name: 'Legacy measure', isRatable: false }),
    ])

    // `isRatable` is true exactly when the server would accept a rating, so a
    // row for anything else is a row that guarantees a refusal. A retired
    // criterion keeps its average on the breakdown and is absent here.
    expect(dialogText()).toContain('Communication')
    expect(dialogText()).toContain('Distribution')
    expect(dialogText()).not.toContain('Legacy measure')
  })

  it('submits every scored row in ONE request', async () => {
    await mountModal([
      criterion({ id: 'c1', name: 'Communication' }),
      criterion({ id: 'c2', name: 'Distribution' }),
      criterion({ id: 'c3', name: 'Compliance' }),
    ])

    scoreButton('Communication', 5)?.click()
    scoreButton('Compliance', 4)?.click()
    await settle()
    submitButton()?.click()
    await settle()

    // One transaction: the endpoint takes the set, the score is recomputed once
    // and the panel refetches once.
    expect(postMock).toHaveBeenCalledTimes(1)
    expect(postMock.mock.calls[0]![0]).toBe(PARTNER_ASSESSMENT_ROUTES.createRating('p1'))
    expect(submitted()).toHaveLength(2)
  })

  it('sends a single rating as an array of one, never as a bare object', async () => {
    await mountModal([criterion({ id: 'c1', name: 'Communication' })])

    scoreButton('Communication', 4)?.click()
    await settle()
    submitButton()?.click()
    await settle()

    // The regression to guard: the endpoint used to take the rating at the top
    // level and now refuses that shape.
    const body = postMock.mock.calls[0]![1] as Record<string, unknown>
    expect(body).not.toHaveProperty('assessmentCriterionId')
    expect(submitted()).toEqual([
      { assessmentCriterionId: 'c1', score: 4, comment: null },
    ])
  })

  it('leaves untouched rows out of the payload', async () => {
    await mountModal([
      criterion({ id: 'c1', name: 'Communication' }),
      criterion({ id: 'c2', name: 'Distribution' }),
    ])

    scoreButton('Distribution', 3)?.click()
    await settle()
    submitButton()?.click()
    await settle()

    // Partial submission is the ordinary case — a reviewer has a view on some
    // criteria and not others.
    expect(submitted().map((r) => r.assessmentCriterionId)).toEqual(['c2'])
  })

  it('keeps the payload in row order', async () => {
    await mountModal([
      criterion({ id: 'c1', name: 'Communication' }),
      criterion({ id: 'c2', name: 'Distribution' }),
      criterion({ id: 'c3', name: 'Compliance' }),
    ])

    // Scored out of order; submitted in the order the rows are read.
    scoreButton('Compliance', 5)?.click()
    scoreButton('Communication', 3)?.click()
    await settle()
    submitButton()?.click()
    await settle()

    // So `Ratings[1].Comment` from the server names something findable.
    expect(submitted().map((r) => r.assessmentCriterionId)).toEqual(['c1', 'c3'])
  })

  it('will not submit with nothing scored', async () => {
    await mountModal([criterion(), criterion({ id: 'c2', name: 'Distribution' })])

    // The server refuses an empty batch; a form that can send one has arranged
    // for a refusal it could have prevented.
    expect(submitButton()?.disabled).toBe(true)
    submitButton()?.click()
    await settle()
    expect(postMock).not.toHaveBeenCalled()
  })

  it('will not submit while a low score has no comment, and says which row', async () => {
    await mountModal([
      criterion({ id: 'c1', name: 'Communication' }),
      criterion({ id: 'c2', name: 'Distribution' }),
    ])

    scoreButton('Communication', 5)?.click()
    scoreButton('Distribution', 2)?.click()
    await settle()

    // THE ASSERTION THIS CHANGE RESTS ON. The server discards the WHOLE batch on
    // that one row — including Communication, which was fine — so a gap here
    // costs everything the reviewer entered. And at eight rows an inert submit
    // that does not say WHERE is a form that only says no.
    expect(submitButton()?.disabled).toBe(true)
    expect(dialogText()).toContain('Needs a comment: Distribution')

    submitButton()?.click()
    await settle()
    expect(postMock).not.toHaveBeenCalled()
  })

  it('submits once the low score carries its reason', async () => {
    await mountModal([criterion({ id: 'c2', name: 'Distribution' })])

    scoreButton('Distribution', 2)?.click()
    await settle()
    await type(textareaFor('Distribution')!, 'three e-mails with no reply')
    submitButton()?.click()
    await settle()

    expect(submitted()).toEqual([
      { assessmentCriterionId: 'c2', score: 2, comment: 'three e-mails with no reply' },
    ])
  })

  it('shows the comment field only once the rule applies', async () => {
    await mountModal([criterion({ id: 'c1', name: 'Communication' })])

    // A textarea on every row makes the sheet mostly empty space.
    expect(textareaFor('Communication')).toBeUndefined()

    scoreButton('Communication', 2)?.click()
    await settle()

    expect(textareaFor('Communication')).toBeDefined()
    expect(dialogText()).toContain('needs a comment saying why')
  })

  it('sends a high score with no comment as absent, not as an empty string', async () => {
    await mountModal([criterion({ id: 'c1', name: 'Communication' })])

    scoreButton('Communication', 4)?.click()
    await settle()
    submitButton()?.click()
    await settle()

    expect(submitted()[0]!.comment).toBeNull()
  })

  it('keeps the whole sheet when the server refuses', async () => {
    await mountModal([criterion({ id: 'c2', name: 'Distribution' })])
    postMock.mockRejectedValue(new Error('boom'))

    scoreButton('Distribution', 2)?.click()
    await settle()
    await type(textareaFor('Distribution')!, 'three e-mails with no reply')
    submitButton()?.click()
    await settle()

    // Nothing was written, so there is nothing to reconcile — and retyping
    // several comments is the worst thing a failed request can cost.
    expect(textareaFor('Distribution')?.value).toBe('three e-mails with no reply')
    expect(successToast).not.toHaveBeenCalled()
  })

  it('shows each row’s standing, with its rating count', async () => {
    await mountModal([
      criterion({ id: 'c1', name: 'Communication', averageScore: 4.5, ratingCount: 2 }),
      criterion({ id: 'c2', name: 'Distribution', averageScore: null, ratingCount: 0 }),
    ])

    // 4.5 from one rating and from twenty are different claims. And an unrated
    // criterion says so rather than showing a zero.
    expect(dialogText()).toContain('4.50')
    expect(dialogText()).toContain('over 2 assessments')
    expect(dialogText()).toContain('Not assessed yet')
  })

  it('says how many rows are scored', async () => {
    await mountModal([
      criterion({ id: 'c1', name: 'Communication' }),
      criterion({ id: 'c2', name: 'Distribution' }),
      criterion({ id: 'c3', name: 'Compliance' }),
    ])

    expect(dialogText()).toContain('0 of 3 assessed')

    scoreButton('Communication', 5)?.click()
    await settle()

    expect(dialogText()).toContain('1 of 3 assessed')
  })
})
