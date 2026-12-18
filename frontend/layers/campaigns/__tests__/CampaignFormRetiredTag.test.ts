// @vitest-environment nuxt
/**
 * CampaignForm in edit mode keeps a tag the campaign holds visible by name even after the tag is retired.
 *
 * The catalogue directory lists ACTIVE tags only, so a retired tag is absent from it. The form hands the field the
 * campaign's own `{ id, name }` refs (`:initial`), and `optionsWith` appends the missing one marked as retired —
 * without that, the field could not name the value and would show nothing or its bare id.
 */
import { describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({
  get: vi.fn(async (url: string) =>
    url === '/api/srm/catalogues'
      ? { tag: [{ id: 't-live', name: 'Donor', code: null }], campaignType: [] }
      : { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }),
  post: vi.fn(),
}))

import CampaignForm from '~~/layers/campaigns/components/CampaignForm.vue'
import { RETIRED_SUFFIX } from '~~/layers/shared/composables/useCataloguesStore'
import type { CampaignDetail } from '~~/layers/campaigns/types/campaign'

function campaign(overrides: Partial<CampaignDetail> = {}): CampaignDetail {
  return {
    id: 'cmp1',
    name: 'Ramadan Appeal',
    campaignType: { id: 'ct1', name: 'Appeal', code: null },
    startDate: '2027-02-01T00:00:00Z',
    endDate: '2027-03-01T00:00:00Z',
    status: { id: 'Draft', name: 'Draft', code: null },
    manager: { id: 'u1', name: 'Amina Yusuf' },
    createdOnUtc: '2026-01-01T00:00:00Z',
    description: null,
    tags: [],
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

describe('CampaignForm edit — a retired tag the campaign holds', () => {
  it('stays visible by name, marked as retired, rather than as its bare id', async () => {
    setActivePinia(createPinia())
    Element.prototype.scrollIntoView = vi.fn()
    const w = await mountSuspended(CampaignForm, {
      props: { mode: 'edit', initial: campaign({ tags: [{ id: 't-old', name: 'Legacy', code: null }] }) },
    })
    await flushPromises()

    expect(w.text()).toContain(`Legacy ${RETIRED_SUFFIX}`)
    expect(w.text()).not.toContain('t-old')
  })
})
