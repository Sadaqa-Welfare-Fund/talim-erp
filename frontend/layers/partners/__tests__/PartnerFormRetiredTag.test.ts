// @vitest-environment nuxt
/**
 * PartnerForm in edit mode keeps a tag the partner holds visible by name even after the tag is retired.
 *
 * The catalogue directory lists ACTIVE tags only, so a retired tag is absent from it. The form hands the field the
 * partner's own `{ id, name }` refs (`:initial`), and `optionsWith` appends the missing one marked as retired —
 * without that, the field could not name the value and would show nothing or its bare id.
 */
import { describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
// The address's CityPicker reads a country's cities as a bare array.
mockNuxtImport('useApi', () => () => ({
  get: vi.fn(async (url: string) =>
    url.includes('/cities')
      ? []
      : url === '/api/srm/catalogues'
      ? {
          tag: [{ id: 't-live', name: 'Donor', code: null }],
          partnerType: [],
          country: [],
          programArea: [],
          redFlag: [],
          dueDiligenceStatus: [],
        }
      : { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }),
  post: vi.fn(),
}))

import PartnerForm from '~~/layers/partners/components/PartnerForm.vue'
import { RETIRED_SUFFIX } from '~~/layers/shared/composables/useCataloguesStore'
import type { PartnerDetail } from '~~/layers/partners/types/partner'

function partner(overrides: Partial<PartnerDetail> = {}): PartnerDetail {
  return {
    id: 'p1',
    name: 'Crescent Relief Foundation',
    website: 'https://crescent.org',
    email: 'contact@crescent.org',
    phone: '+254700000000',
    address: {
      line1: '12 Moi Ave',
      line2: null,
      city: 'Nairobi',
      state: null,
      postalCode: null,
      country: { id: 'co1', name: 'Kenya' },
    },
    partnerType: { id: 'pt1', name: 'NGO' },
    status: { id: 'Active', name: 'Active' },
    riskLevel: { id: 'Low', name: 'Low' },
    dueDiligenceStatus: { id: 'NotStarted', name: 'Not Started' },
    mouSigned: false,
    approvedForNewProjects: false,
    recommendationSummary: null,
    countries: [],
    languages: [],
    servedProgramAreas: [],
    programAreaJudgements: [],
    redFlags: [],
    tags: [],
    bankAccounts: [],
    primaryContact: null,
    createdOnUtc: '2026-07-01T00:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    dueDiligenceChangedOnUtc: null,
    dueDiligenceChangedBy: null,
    approvedOnUtc: null,
    approvedBy: null,
    approvalReason: null,
    mouSignedOnUtc: null,
    mouSignedBy: null,
    ...overrides,
  } as PartnerDetail
}

describe('PartnerForm edit — a retired tag the partner holds', () => {
  it('stays visible by name, marked as retired, rather than as its bare id', async () => {
    setActivePinia(createPinia())
    Element.prototype.scrollIntoView = vi.fn()
    const w = await mountSuspended(PartnerForm, {
      props: { mode: 'edit', initial: partner({ tags: [{ id: 't-old', name: 'Legacy', code: null }] }) },
    })
    await flushPromises()

    expect(w.text()).toContain(`Legacy ${RETIRED_SUFFIX}`)
    expect(w.text()).not.toContain('t-old')
  })
})
