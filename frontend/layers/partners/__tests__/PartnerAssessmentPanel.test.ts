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

const toast = vi.hoisted(() => ({ success: vi.fn(), info: vi.fn(), error: vi.fn() }))
mockNuxtImport('useAppToast', () => () => toast)

const navigateMock = vi.hoisted(() => vi.fn())
mockNuxtImport('navigateTo', () => navigateMock)

const perms = vi.hoisted(() => ({ value: [] as string[] }))
const myId = vi.hoisted(() => ({ value: 'u-me' as string | null }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (p: string) => perms.value.includes(p),
  id: computed(() => myId.value),
}))

import { ModalStub } from '~~/tests/helpers/modal-stub'
import PartnerAssessmentPanel from '~~/layers/partners/components/PartnerAssessmentPanel.vue'
import { PARTNER_ASSESSMENT_ROUTES } from '~~/layers/partners/constants/partner-assessment-routes'
import type { CatalogueRef } from '~~/layers/partners/types/partner'
import type {
  PartnerAssessmentCriterionScore,
  PartnerAssessmentRating,
  PartnerAssessmentScore,
} from '~~/layers/partners/types/partner-assessment'

const NGO: CatalogueRef = { id: 't-ngo', name: 'NGO', code: null }

/** A catalogue reference as every read returns one. */
function ref(id: string, name: string) {
  return { id, name, code: null }
}

/** One row of the score: the criterion, plus this partner's standing on it. */
function criterion(
  overrides: Partial<PartnerAssessmentCriterionScore> & { id?: string, name?: string } = {},
): PartnerAssessmentCriterionScore {
  const { id = 'c1', name = 'Communication', ...rest } = overrides
  return {
    criterion: ref(id, name),
    isRatable: true,
    averageScore: 4,
    ratingCount: 2,
    ...rest,
  }
}

function score(overrides: Partial<PartnerAssessmentScore> = {}): PartnerAssessmentScore {
  return {
    partnerId: 'p1',
    overallScore: 4,
    ratedCriterionCount: 1,
    criteria: [criterion()],
    ...overrides,
  }
}

function rating(overrides: Partial<PartnerAssessmentRating> = {}): PartnerAssessmentRating {
  return {
    id: 'r1',
    partnerId: 'p1',
    criterion: ref('c1', 'Communication'),
    score: 2,
    comment: 'three e-mails with no reply',
    ratedBy: { id: 'u-me', name: 'Ana Silva' },
    createdOnUtc: '2026-01-01T00:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

/**
 * Both reads answer from one mock, routed by url — the panel issues them as a
 * pair and the order is an implementation detail this test should not pin.
 */
function wire(s: PartnerAssessmentScore | null, ratings: PartnerAssessmentRating[] = []) {
  getMock.mockImplementation((url: string) => {
    if (url === PARTNER_ASSESSMENT_ROUTES.score('p1')) {
      return s ? Promise.resolve(s) : Promise.reject(new Error('nope'))
    }
    return Promise.resolve({
      items: ratings,
      page: 1,
      pageSize: 5,
      totalCount: ratings.length,
      totalPages: 1,
    })
  })
}

function mountPanel(partnerType: CatalogueRef | null = NGO) {
  const pinia = createPinia()
  setActivePinia(pinia)
  return mountSuspended(PartnerAssessmentPanel, {
    props: { partnerId: 'p1', partnerType },
    global: { plugins: [pinia], stubs: { UModal: ModalStub } },
  })
}

/** Lets the two onMounted fetches settle before the assertions read the DOM. */
const settle = () => new Promise((r) => setTimeout(r, 0))

/** The rendered "New Assessment" control, or undefined when it is not offered. */
function rateButton(wrapper: Awaited<ReturnType<typeof mountPanel>>) {
  return wrapper.findAll('button').find((b) => b.text().includes('New Assessment'))
}

/**
 * The per-criterion averages are folded away by default — the card is a summary,
 * so a test that reads them has to open them the way a reader does.
 */
async function openBreakdown(wrapper: Awaited<ReturnType<typeof mountPanel>>) {
  const toggle = wrapper.findAll('button').find((b) => b.text().includes('breakdown'))
  await toggle?.trigger('click')
  await settle()
}

beforeEach(() => {
  getMock.mockReset()
  postMock.mockReset()
  navigateMock.mockReset()
  Object.values(toast).forEach((f) => f.mockReset())
  wire(score())
  perms.value = []
  myId.value = 'u-me'
})

describe('PartnerAssessmentPanel', () => {
  it('opens on the PARTNER score endpoint and never calls the catalogue', async () => {
    await mountPanel()
    await settle()

    const urls = getMock.mock.calls.map((c) => c[0] as string)
    expect(urls).toContain('/api/partners/p1/assessment-score')
    // The whole point of the score endpoint returning criteria WITH figures: an
    // assessor holds partner permissions and need not hold catalogue ones.
    expect(urls.some((u) => u.includes('/api/srm/catalogues'))).toBe(false)
    // The score takes no parameters beyond the path id.
    expect(getMock.mock.calls[0]![1]).toBeUndefined()
  })

  it('renders an unrated partner as unrated, never as zero', async () => {
    wire(score({ overallScore: null, ratedCriterionCount: 0, criteria: [
      criterion({ averageScore: null, ratingCount: 0 }),
    ] }))

    const wrapper = await mountPanel()
    await settle()

    // 0 is outside the 1–5 band a rating can carry, so it could only ever be a
    // rendering mistake — and an em dash in a score position reads as a
    // recorded blank rather than as an assessment that has not happened.
    expect(wrapper.text()).toContain('Not assessed')
    expect(wrapper.text()).not.toContain('0.00')
    await openBreakdown(wrapper)
    // Scoped to the criterion row: an em dash in a rating column reads as a
    // recorded blank rather than as a rating that never happened.
    const row = wrapper.find('li').text()
    expect(row).toContain('Not assessed')
    expect(row).not.toContain('—')
    expect(row).not.toContain('0')
  })

  it('shows the overall figure against its ceiling, as the detail header does', async () => {
    wire(score({ overallScore: 3 }))

    const wrapper = await mountPanel()
    await settle()

    // Same number, one click apart from the header — so the same treatment.
    // 3.00 means nothing until the scale is known.
    expect(wrapper.text()).toContain('3.00')
    expect(wrapper.text()).toContain('/ 5')
    expect(wrapper.find('[aria-label]').attributes('aria-label'))
      .toBe('Overall score: 3.00 out of 5')
  })

  it('drops the ceiling when there is no figure to measure', async () => {
    wire(score({ overallScore: null, ratedCriterionCount: 0 }))

    const wrapper = await mountPanel()
    await settle()

    expect(wrapper.text()).toContain('Not assessed')
    expect(wrapper.text()).not.toContain('/ 5')
  })

  it('says how many criteria the overall figure covers', async () => {
    wire(score({
      overallScore: 3,
      ratedCriterionCount: 2,
      criteria: [
        criterion({ id: 'c1' }),
        criterion({ id: 'c2', name: 'Distribution' }),
        criterion({ id: 'c3', name: 'Governance', averageScore: null, ratingCount: 0 }),
      ],
    }))

    const wrapper = await mountPanel()
    await settle()

    // A figure computed from two criteria is not a figure about five.
    expect(wrapper.text()).toContain('Averaged over 2 of 3 criteria')
  })

  it('folds the breakdown away, and keeps every average with its count inside', async () => {
    wire(score({ criteria: [criterion({ averageScore: 4.5, ratingCount: 1 })] }))

    const wrapper = await mountPanel()
    await settle()

    // Listing every criterion made the card grow with the CATALOGUE rather than
    // with this partner, pushing the ratings off screen.
    expect(wrapper.text()).not.toContain('4.50')
    expect(wrapper.text()).toContain('Show breakdown')

    await openBreakdown(wrapper)

    // Folding changes WHEN an average is read, not whether it travels with its
    // count: 4.5 from one rating and 4.5 from twenty are different claims.
    expect(wrapper.text()).toContain('4.50')
    expect(wrapper.text()).toContain('1 assessment')
  })

  it('offers ONE way to write, and only to a manager', async () => {
    const readOnly = await mountPanel()
    await settle()
    expect(readOnly.findAll('button[data-slot="base"]').map((b) => b.text()))
      .not.toContain('New Assessment')

    perms.value = ['srm:partners.manage']
    const manager = await mountPanel()
    await settle()
    // One entry point, not one per criterion — a control per row would put back
    // the length that folding the breakdown took out. The criterion is chosen
    // inside the form.
    expect(manager.findAll('button[data-slot="base"]').filter((b) => b.text() === 'New Assessment'))
      .toHaveLength(1)
  })

  it('says an unrateable criterion still counts, without saying why it is unrateable', async () => {
    wire(score({ criteria: [
      criterion({ id: 'c1', isRatable: true }),
      criterion({ id: 'c2', name: 'Legacy', isRatable: false }),
    ] }))

    const wrapper = await mountPanel()
    await settle()
    await openBreakdown(wrapper)

    // Retired and "of a type the partner has left" are indistinguishable on the
    // wire, so the panel claims neither. That the assessments still count is the
    // part that is true either way.
    expect(wrapper.text()).toContain('earlier assessments still count')
  })

  it('disables the rating action for a caller with no mirrored local user', async () => {
    perms.value = ['srm:partners.manage']
    myId.value = null

    const wrapper = await mountPanel()
    await settle()

    // The server refuses the write when it cannot resolve the author. Catching
    // it here trades a guaranteed 400 for a control that explains itself.
    expect(rateButton(wrapper)?.attributes('disabled')).toBeDefined()
  })

  it('disables the rating action when nothing is rateable', async () => {
    perms.value = ['srm:partners.manage']
    wire(score({ criteria: [criterion({ isRatable: false })] }))

    const wrapper = await mountPanel()
    await settle()

    // Not a refusal — the catalogue has nothing to offer, and the form would
    // open onto an empty picker.
    expect(rateButton(wrapper)?.attributes('disabled')).toBeDefined()
  })

  it('names a history row from the rating itself, retired criterion included', async () => {
    wire(
      score({ criteria: [
        criterion({ id: 'c1' }),
        criterion({ id: 'c-old', name: 'Legacy measure', isRatable: false }),
      ] }),
      [rating({ id: 'r1', criterion: ref('c-old', 'Legacy measure') })],
    )

    const wrapper = await mountPanel()
    await settle()

    // The rating carries its own criterion, named — so a retired one renders
    // with no join and no lookup of any kind.
    expect(wrapper.text()).toContain('Legacy measure')
    const urls = getMock.mock.calls.map((c) => c[0] as string)
    expect(urls.filter((u) => u.includes('assessment'))).toHaveLength(2)
  })

  it('lists a rating that carries no comment', async () => {
    wire(score(), [
      rating({ id: 'r1', score: 5, comment: null }),
      rating({ id: 'r2', score: 2, comment: 'late twice' }),
    ])

    const wrapper = await mountPanel()
    await settle()

    // A 5 with nothing written is a complete record and it counts toward the
    // average. The API has no "has comment" filter, so dropping those rows
    // would leave the list and its total describing different sets.
    expect(wrapper.text()).toContain('2 assessments recorded')
    expect(wrapper.text()).toContain('late twice')
  })

  it('offers retraction only on the caller’s own rating', async () => {
    perms.value = ['srm:partners.manage']
    wire(score(), [
      rating({ id: 'r1', ratedBy: { id: 'u-me', name: 'Ana Silva' } }),
      rating({ id: 'r2', ratedBy: { id: 'u-other', name: 'Bruno Costa' } }),
    ])

    const wrapper = await mountPanel()
    await settle()

    // The server answers 403 for anybody else's, deliberately — so offering the
    // control would produce a refusal the caller could be spared. `UIcon` is
    // globally stubbed in tests as `<u-icon-stub name="...">`, so the icon is
    // matched there rather than on a component prop this suite can't import.
    expect(wrapper.findAll('button[data-slot="base"]').filter((b) => b.find('[name="i-lucide-trash-2"]').exists()))
      .toHaveLength(1)
  })

  it('says nothing has been recorded when the history is empty', async () => {
    wire(score(), [])

    const wrapper = await mountPanel()
    await settle()

    expect(wrapper.text()).toContain('Nothing recorded yet')
  })

  it('blames the catalogue when the type has no criteria, and names it', async () => {
    wire(score({ overallScore: null, ratedCriterionCount: 0, criteria: [] }))

    const wrapper = await mountPanel()
    await settle()

    // The gap is in the catalogue, not in this partner.
    expect(wrapper.text()).toContain('No criteria for NGO yet')
  })

  it('offers to add criteria only to a caller who may curate', async () => {
    wire(score({ criteria: [] }))

    const without = await mountPanel()
    await settle()
    expect(without.findAll('button[data-slot="base"]').map((b) => b.text()))
      .not.toContain('Add Criteria')

    perms.value = ['srm:catalogues.manage']
    const withCuration = await mountPanel()
    await settle()
    expect(withCuration.findAll('button[data-slot="base"]').map((b) => b.text()))
      .toContain('Add Criteria')
  })

  describe('adding criteria from the tab', () => {
    beforeEach(() => {
      perms.value = ['srm:catalogues.manage', 'srm:partners.manage']
      wire(score({ overallScore: null, ratedCriterionCount: 0, criteria: [] }))
    })

    async function openAdd() {
      const wrapper = await mountPanel()
      await settle()
      await wrapper.findAll('button[data-slot="base"]').find((b) => b.text() === 'Add Criteria')!.trigger('click')
      await settle()
      return wrapper
    }

    async function submit(wrapper: Awaited<ReturnType<typeof mountPanel>>, ...names: string[]) {
      for (let i = 1; i < names.length; i++) {
        await wrapper.findAll('button').find((b) => b.text() === 'Add Another')!.trigger('click')
      }
      const inputs = wrapper.findComponent(ModalStub).findAll('input')
      for (const [i, name] of names.entries()) await inputs[i]!.setValue(name)
      await wrapper.findAll('button').find((b) => /^Add( \d+)?$/.test(b.text()))!.trigger('click')
      await settle()
      await settle()
    }

    it('opens the dialog on the tab, named for the type, instead of leaving it', async () => {
      const wrapper = await openAdd()

      expect(navigateMock).not.toHaveBeenCalled()
      const modal = wrapper.findComponent(ModalStub)
      expect(modal.props('open')).toBe(true)
      expect(modal.props('title')).toBe('Add criteria to NGO')
    })

    it('creates them under the partner type and turns the tab into the summary', async () => {
      const wrapper = await openAdd()
      postMock.mockResolvedValue(undefined)
      wire(score({ overallScore: null, ratedCriterionCount: 0, criteria: [
        criterion({ id: 'c1', name: 'Communication', averageScore: null, ratingCount: 0 }),
        criterion({ id: 'c2', name: 'Governance', averageScore: null, ratingCount: 0 }),
      ] }))

      await submit(wrapper, 'Communication', 'Governance')

      expect(postMock).toHaveBeenCalledWith(
        '/api/srm/catalogues/partner-types/t-ngo/assessment-criteria',
        [{ name: 'Communication' }, { name: 'Governance' }],
      )
      expect(toast.success).toHaveBeenCalledWith('2 criteria added', undefined)
      expect(wrapper.findComponent(ModalStub).props('open')).toBe(false)
      // The empty state gives way, and the next thing to do is to assess.
      expect(wrapper.text()).not.toContain('No criteria for NGO yet')
      expect(wrapper.text()).toContain('2 criteria defined, none assessed yet')
      expect(rateButton(wrapper)?.attributes('disabled')).toBeUndefined()
    })

    it('says so when the type already holds the name, and points at the catalogue', async () => {
      const wrapper = await openAdd()
      postMock.mockResolvedValue(undefined)
      // Still empty after the write: the server skipped a name already under
      // the type — a retired one, since an active one would be listed.

      await submit(wrapper, 'Legacy')

      expect(toast.success).not.toHaveBeenCalled()
      expect(toast.info).toHaveBeenCalledWith(
        'Legacy is already under NGO',
        'It may be retired — restore it in the catalogue.',
      )
    })

    it('keeps the dialog and its draft when the write is refused', async () => {
      const wrapper = await openAdd()
      postMock.mockRejectedValue(new Error('No such partner type'))

      await submit(wrapper, 'Communication')

      expect(wrapper.findComponent(ModalStub).props('open')).toBe(true)
      expect(toast.success).not.toHaveBeenCalled()
    })

    it('still reaches the catalogue for renaming and retiring', async () => {
      const wrapper = await mountPanel()
      await settle()

      await wrapper.findAll('button[data-slot="base"]').find((b) => b.text() === 'Manage in Catalogue')!.trigger('click')

      expect(navigateMock).toHaveBeenCalledWith('/system-settings/catalogues/partnerType')
    })
  })

  it('points at the profile when the partner has no type and nothing was ever rated', async () => {
    wire(score({ overallScore: null, ratedCriterionCount: 0, criteria: [] }))

    const wrapper = await mountPanel(null)
    await settle()

    expect(wrapper.text()).toContain('This partner has no type')
  })

  it('shows nothing from the previous partner when the score fails', async () => {
    wire(null)

    const wrapper = await mountPanel()
    await settle()

    // useApi has already surfaced the reason; an empty panel beside its toast is
    // honest, where a stale score under this partner's name would not be.
    expect(wrapper.text()).not.toContain('4.00')
  })
})
