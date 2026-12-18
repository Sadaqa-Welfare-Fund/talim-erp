// @vitest-environment nuxt
/**
 * ProjectForm in edit mode keeps a tag the project holds visible by name even after the tag is retired.
 *
 * The catalogue directory lists ACTIVE tags only, so a retired tag is absent from it. The form hands the field the
 * project's own `{ id, name }` refs (`:initial`), and `optionsWith` appends the missing one marked as retired —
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
      ? { tag: [{ id: 't-live', name: 'Donor', code: null }], projectType: [], projectPriority: [], country: [], currency: [] }
      : { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }),
  post: vi.fn(),
}))

import ProjectForm from '~~/layers/projects/components/ProjectForm.vue'
import { RETIRED_SUFFIX } from '~~/layers/shared/composables/useCataloguesStore'
import type { ProjectDetail } from '~~/layers/projects/types/project'

function project(overrides: Partial<ProjectDetail> = {}): ProjectDetail {
  return {
    id: 'pr1',
    code: '2027-RAM-YEM-01',
    year: 2027,
    title: 'Winter appeal',
    projectType: { id: 'pt1', name: 'Relief', code: null },
    campaign: { id: 'c1', name: 'Ramadan' },
    partner: { id: 'p1', name: 'Helping Hands' },
    manager: { id: 'u1', name: 'Amina Yusuf' },
    country: { id: 'co1', name: 'Yemen', code: 'YE' },
    priority: { id: 'Medium', name: 'Medium', code: null },
    status: { id: 'Draft', name: 'Draft', code: null },
    isPaused: false,
    isDelayed: false,
    startDate: '2027-01-01T00:00:00Z',
    endDate: '2027-03-01T00:00:00Z',
    isOngoing: false,
    createdOnUtc: '2026-01-01T00:00:00Z',
    description: 'Blankets',
    city: null,
    currency: { id: 'cu1', name: 'US Dollar', code: 'USD' },
    exchangeRateToBase: 1,
    pauseReason: null,
    pausedBy: null,
    pausedOnUtc: null,
    targetQty: 10,
    beneficiaryCount: 100,
    tags: [],
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

describe('ProjectForm edit — a retired tag the project holds', () => {
  it('stays visible by name, marked as retired, rather than as its bare id', async () => {
    setActivePinia(createPinia())
    Element.prototype.scrollIntoView = vi.fn()
    const w = await mountSuspended(ProjectForm, {
      props: { mode: 'edit', initial: project({ tags: [{ id: 't-old', name: 'Legacy', code: null }] }) },
    })
    await flushPromises()

    expect(w.text()).toContain(`Legacy ${RETIRED_SUFFIX}`)
    expect(w.text()).not.toContain('t-old')
  })
})
