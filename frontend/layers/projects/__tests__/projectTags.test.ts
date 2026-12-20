/**
 * Tags on a project: the form carries them, the edit's FULL REPLACE sends them (an omitted `tagIds` clears every
 * tag server-side), the detail profile names them (`ProjectProfile.test.ts`), and the list filters on them.
 *
 * Same split as `campaignTags.test.ts`: what reaches the wire is pinned through the real `project-form.ts`, the
 * form's binding is read from source (the field's behaviour is `CatalogueSelect.test.ts`'s).
 *
 * That a retired tag the record holds still shows by name is mounted for real in `ProjectFormRetiredTag.test.ts`.
 */
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useProjectsListStore } from '~~/layers/projects/stores/useProjectsListStore'
import {
  buildCreateProjectPayload,
  buildUpdateProjectPayload,
  projectFormStateFrom,
} from '~~/layers/projects/constants/project-form'
import type { ProjectDetail } from '~~/layers/projects/types/project'

const URGENT = { id: 't-urgent', name: 'Urgent', code: null }
const DONOR = { id: 't-donor', name: 'Donor', code: null }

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

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
})

describe('the project form carries tags', () => {
  it('starts a new project with no tags', () => {
    expect(projectFormStateFrom().tags).toEqual([])
  })

  it('prefills the tags the project holds, by id', () => {
    expect(projectFormStateFrom(project({ tags: [URGENT, DONOR] })).tags).toEqual(['t-urgent', 't-donor'])
  })

  it('sends the chosen tags as tagIds on create', () => {
    const form = projectFormStateFrom(project())
    form.tags.push('t-donor')
    expect(buildCreateProjectPayload(form).tagIds).toEqual(['t-donor'])
  })

  it('sends the chosen tags as tagIds on update', () => {
    const form = projectFormStateFrom(project({ tags: [URGENT] }))
    form.tags.push('t-donor')
    expect(buildUpdateProjectPayload(form).tagIds).toEqual(['t-urgent', 't-donor'])
  })

  // Edit is a full replace: a payload without tagIds would wipe the tags of every project saved from the form.
  it('sends an empty tagIds on update rather than omitting it', () => {
    expect(buildUpdateProjectPayload(projectFormStateFrom(project()))).toHaveProperty('tagIds', [])
  })

  it('does not share the array with the form', () => {
    const form = projectFormStateFrom(project({ tags: [URGENT] }))
    const payload = buildUpdateProjectPayload(form)
    form.tags.push('t-donor')
    expect(payload.tagIds).toEqual(['t-urgent'])
  })
})

// The extraction must not change what the form already sent.
describe('the project form keeps its existing payloads', () => {
  it('sends only the editable slice on update', () => {
    const body = buildUpdateProjectPayload(projectFormStateFrom(project()))
    for (const immutable of ['year', 'projectTypeId', 'campaignId', 'countryId', 'currencyId', 'exchangeRateToBase'])
      expect(body).not.toHaveProperty(immutable)
  })

  it('sends a null end date for an ongoing project', () => {
    const form = projectFormStateFrom(project({ isOngoing: true }))
    expect(buildCreateProjectPayload(form).endDate).toBeNull()
    expect(buildUpdateProjectPayload(form).endDate).toBeNull()
  })

  it('sends the full create shape from the prefilled values', () => {
    expect(buildCreateProjectPayload(projectFormStateFrom(project()))).toEqual({
      title: 'Winter appeal',
      year: 2027,
      projectTypeId: 'pt1',
      campaignId: 'c1',
      partnerId: 'p1',
      countryId: 'co1',
      startDate: '2027-01-01T00:00:00.000Z',
      endDate: '2027-03-01T00:00:00.000Z',
      priority: 'Medium',
      isOngoing: false,
      currencyId: 'cu1',
      exchangeRateToBase: 1,
      cityId: null,
      description: 'Blankets',
      managerUserId: 'u1',
      targetQty: 10,
      beneficiaryCount: 100,
      tagIds: [],
    })
  })
})

describe('ProjectForm binds tags', () => {
  const src = readFileSync(join(__dirname, '..', 'components', 'ProjectForm.vue'), 'utf8')
  const field = () =>
    (src.match(/<CatalogueSelect\b[\s\S]*?\/?>/g) ?? []).find(t => t.includes('catalogue="tag"')) ?? ''

  it('binds the tags through CatalogueSelect as a multiple tag field', () => {
    expect(field()).toMatch(/\bmultiple\b/)
    expect(field()).toMatch(/v-model="form\.tags"/)
  })

  it('loads the tag catalogue for the field to read', () => {
    expect(src).toMatch(/ensureLoaded\(\s*\[[^\]]*'tag'[^\]]*\]/)
  })

  it('builds its payloads through project-form', () => {
    expect(src).toMatch(/buildCreateProjectPayload\(form\)/)
    expect(src).toMatch(/buildUpdateProjectPayload\(form\)/)
  })
})

describe('the projects list filters by tag', () => {
  const lastParams = () => getMock.mock.calls.at(-1)![1] as Record<string, unknown>

  it('sends the chosen tags as tagIds', async () => {
    const store = useProjectsListStore()
    store.tagIds = ['t-urgent', 't-donor']
    await store.fetch()
    expect(lastParams().tagIds).toEqual(['t-urgent', 't-donor'])
  })

  it('omits tagIds when no tag is chosen', async () => {
    await useProjectsListStore().fetch()
    expect(lastParams()).not.toHaveProperty('tagIds')
  })

  it('counts a chosen tag as an active filter', () => {
    const store = useProjectsListStore()
    store.tagIds = ['t-urgent']
    expect(store.hasActiveFilters).toBe(true)
  })

  it('clears the tags on reset', async () => {
    const store = useProjectsListStore()
    store.tagIds = ['t-urgent']
    await store.resetFilters()
    expect(store.tagIds).toEqual([])
    expect(lastParams()).not.toHaveProperty('tagIds')
  })

  it('restores the tags from a shared link', () => {
    const store = useProjectsListStore()
    store.hydrateFromQuery({ tagIds: ['t-urgent', 't-donor'] })
    expect(store.tagIds).toEqual(['t-urgent', 't-donor'])
  })

  it('restores a single tag from a shared link', () => {
    const store = useProjectsListStore()
    store.hydrateFromQuery({ tagIds: 't-urgent' })
    expect(store.tagIds).toEqual(['t-urgent'])
  })

  // The bar holds search and the working statuses; the tag filter lives in the Filters popover (desktop) and sheet (phone).
  describe('the list filters', () => {
    const source = (file: string) => readFileSync(join(__dirname, '..', 'components', file), 'utf8')
    const popover = source('ProjectFilters.vue')
    const sheet = source('ProjectFiltersSheet.vue')

    it('offers a tag filter bound to the draft', () => {
      expect(popover).toMatch(/v-model="draft\.tagIds"[\s\S]*?:items="tagFilterItems"/)
      // List rows carry no tags, so nothing on screen can name a retired tag still selected (as on partners).
      for (const src of [popover, sheet]) {
        expect(src).toMatch(/cat\.optionsForFilter\('tag', draft\.tagIds, \[\]\)/)
        expect(src).not.toMatch(/projects\.items\.flatMap\(\(row\) => row\.tags\)/)
      }
    })

    it('loads the tag catalogue for the filter', () => {
      for (const src of [popover, sheet]) expect(src).toMatch(/ensureLoaded\(\[[^\]]*'tag'[^\]]*\]\)/)
    })
  })
})
