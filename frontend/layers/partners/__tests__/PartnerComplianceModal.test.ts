// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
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

const putMock = vi.hoisted(() => vi.fn())
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ put: putMock, get: getMock }))

import PartnerComplianceModal from '~~/layers/partners/components/PartnerComplianceModal.vue'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import type { PartnerDetail } from '~~/layers/partners/types/partner'
import { ModalStub } from '~~/tests/helpers/modal-stub'

const ref_ = (id: string, name: string) => ({ id, name, code: null })

/** Retired from its catalogue, still held by the partner. */
const RETIRED_FLAG = ref_('f-old', 'Sanctions Concern')
const LIVE_FLAG = ref_('f1', 'Financial Irregularity')
const RETIRED_AREA = { id: 'a-old', name: 'Cash Transfer', code: null }
const LIVE_AREA = { id: 'a1', name: 'Education', code: null }

function partner(overrides: Record<string, unknown> = {}): PartnerDetail {
  return {
    id: 'p1',
    name: 'Crescent Relief Foundation',
    partnerType: ref_('t-ngo', 'NGO'),
    status: ref_('Active', 'Active'),
    riskLevel: ref_('High', 'High'),
    dueDiligenceStatus: ref_('NotStarted', 'Not Started'),
    address: null,
    countries: [],
    languages: [],
    servedProgramAreas: [],
    programAreaJudgements: [{ ...LIVE_AREA, role: 'RecommendedFor' }],
    redFlags: [LIVE_FLAG],
    tags: [],
    recommendationSummary: 'Strong in the south.',
    bankAccounts: [],
    mouSigned: false,
    approvedForNewProjects: false,
    ...overrides,
  } as unknown as PartnerDetail
}

/**
 * The catalogues the modal reads, loaded through the real path rather than by
 * poking the store's state. `redFlag` deliberately omits the retired flag and
 * `programArea` the retired area — which is exactly what a retired row looks
 * like on the wire: gone from the catalogue, still on the partner.
 */
async function seedCatalogues() {
  getMock.mockResolvedValue({
    redFlag: [LIVE_FLAG],
    programArea: [LIVE_AREA],
    dueDiligenceStatus: [ref_('NotStarted', 'Not Started'), ref_('Approved', 'Approved')],
  })
  const cat = useCataloguesStore()
  await cat.ensureLoaded(['redFlag', 'programArea', 'dueDiligenceStatus'])
  return cat
}


async function mountModal(p: PartnerDetail = partner()) {
  const pinia = createPinia()
  setActivePinia(pinia)
  await seedCatalogues()
  return mountSuspended(PartnerComplianceModal, {
    props: { partner: p, visible: true },
    global: { plugins: [pinia], stubs: { UModal: ModalStub } },
  })
}

type Option = { id: string, name: string }

/**
 * The options a catalogue picker was handed. Each is a `CatalogueSelect`, so its menu is a `UInputMenu`, in source
 * order: red flags, then the three judgement roles.
 */
function pickerOptions(wrapper: Awaited<ReturnType<typeof mountModal>>, index: number) {
  return wrapper.findAllComponents({ name: 'UInputMenu' })[index]?.props('items') as Option[]
}

const redFlagOptions = (wrapper: Awaited<ReturnType<typeof mountModal>>) => pickerOptions(wrapper, 0)

/** By role: 0 = recommended, 1 = caution, 2 = avoid. */
const programAreaOptions = (wrapper: Awaited<ReturnType<typeof mountModal>>, role: number) =>
  pickerOptions(wrapper, role + 1)

beforeEach(() => {
  putMock.mockReset()
  getMock.mockReset()
  putMock.mockImplementation(async (_url: string, body: unknown) => ({ ...partner(), ...(body as object) }))
})

describe('PartnerComplianceModal', () => {
  it('sends all four compliance fields when only one was changed', async () => {
    const wrapper = await mountModal()

    // Change the due-diligence status alone, the way a user opening this modal
    // usually does. It is the only single-choice select here — risk level was
    // removed when the level became derived from the assessment score.
    const status = wrapper.findAllComponents({ name: 'USelectMenu' }).find((s) => !s.props('multiple'))
    status!.vm.$emit('update:modelValue', 'Approved')
    await nextTick()
    await wrapper.findAll('button[data-slot="base"]')
      .find((b) => b.text().includes('Save Compliance'))!.trigger('click')
    await flushPromises()

    // THE FULL-REPLACE ASSERTION. The endpoint takes all four on every save; an
    // omitted `programAreaJudgements` empties them rather than leaving them
    // alone. A test checking only the changed field passes while the other three
    // are being cleared.
    //
    // riskLevel is absent and that is the point: it is derived from the assessment
    // score server-side, and this surface no longer sends one.
    const [, body] = putMock.mock.calls[0]!
    expect(body).toMatchObject({
      dueDiligenceStatus: 'Approved',
      recommendationSummary: 'Strong in the south.',
      redFlagIds: [LIVE_FLAG.id],
      programAreaJudgements: [{ programAreaId: LIVE_AREA.id, role: 'RecommendedFor' }],
    })
  })

  it('offers a red flag the partner holds after it was retired', async () => {
    const wrapper = await mountModal(partner({ redFlags: [LIVE_FLAG, RETIRED_FLAG] }))

    // The compliance write is a full replace, and a value the picker cannot
    // display is one the user can neither see nor remove — while the Red flags
    // card DIRECTLY BEHIND this dialog still shows it. One surface, two answers
    // about the same partner.
    const ids = redFlagOptions(wrapper).map((o) => o.id)
    expect(ids).toContain(RETIRED_FLAG.id)
    expect(redFlagOptions(wrapper).find((o) => o.id === RETIRED_FLAG.id)!.name).toContain('retired')
  })

  it('offers a retired programme area to every judgement role', async () => {
    const wrapper = await mountModal(partner({
      programAreaJudgements: [{ ...RETIRED_AREA, role: 'AvoidFor' }],
    }))

    // One list feeds all three roles, so a row retired while held under any of
    // them must survive in each — the user may be moving it between roles.
    for (const role of [0, 1, 2]) {
      expect(programAreaOptions(wrapper, role).map((o) => o.id)).toContain(RETIRED_AREA.id)
    }
  })

  it('refuses to save without the one required field', async () => {
    const wrapper = await mountModal(partner({ dueDiligenceStatus: null }))

    await wrapper.findAll('button[data-slot="base"]')
      .find((b) => b.text().includes('Save Compliance'))!.trigger('click')
    await flushPromises()

    expect(putMock).not.toHaveBeenCalled()
    expect(wrapper.text()).toContain('Due diligence status is required')
  })
})
