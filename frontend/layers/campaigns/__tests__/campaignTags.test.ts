// @vitest-environment nuxt
/**
 * Tags on a campaign: the form carries them, the edit's FULL REPLACE sends them (an omitted `tagIds` clears every
 * tag server-side), the detail profile names them, and the list filters on them.
 *
 * The form's binding is read from source, as `contactTags.test.ts` does: the field's behaviour is
 * `CatalogueSelect.test.ts`'s, and what reaches the wire is pinned here through the real `campaign-form.ts`.
 *
 * That a retired tag the record holds still shows by name is mounted for real in `CampaignFormRetiredTag.test.ts`.
 */
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import CampaignProfile from '~~/layers/campaigns/components/CampaignProfile.vue'
import { useCampaignsListStore } from '~~/layers/campaigns/stores/useCampaignsListStore'
import {
  buildCreateCampaignPayload,
  buildUpdateCampaignPayload,
  campaignFormStateFrom,
} from '~~/layers/campaigns/constants/campaign-form'
import type { CampaignDetail } from '~~/layers/campaigns/types/campaign'

const URGENT = { id: 't-urgent', name: 'Urgent', code: null }
const DONOR = { id: 't-donor', name: 'Donor', code: null }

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

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
})

describe('the campaign form carries tags', () => {
  it('starts a new campaign with no tags', () => {
    expect(campaignFormStateFrom().tags).toEqual([])
  })

  it('prefills the tags the campaign holds, by id', () => {
    expect(campaignFormStateFrom(campaign({ tags: [URGENT, DONOR] })).tags).toEqual(['t-urgent', 't-donor'])
  })

  it('sends the chosen tags as tagIds on create', () => {
    const form = campaignFormStateFrom(campaign())
    form.tags.push('t-donor')
    expect(buildCreateCampaignPayload(form).tagIds).toEqual(['t-donor'])
  })

  it('sends the chosen tags as tagIds on update', () => {
    const form = campaignFormStateFrom(campaign({ tags: [URGENT] }))
    form.tags.push('t-donor')
    expect(buildUpdateCampaignPayload(form).tagIds).toEqual(['t-urgent', 't-donor'])
  })

  // Edit is a full replace: a payload without tagIds would wipe the tags of every campaign saved from the form.
  it('sends an empty tagIds on update rather than omitting it', () => {
    expect(buildUpdateCampaignPayload(campaignFormStateFrom(campaign()))).toHaveProperty('tagIds', [])
  })

  it('does not share the array with the form', () => {
    const form = campaignFormStateFrom(campaign({ tags: [URGENT] }))
    const payload = buildUpdateCampaignPayload(form)
    form.tags.push('t-donor')
    expect(payload.tagIds).toEqual(['t-urgent'])
  })

  it('never sends status on update', () => {
    expect(buildUpdateCampaignPayload(campaignFormStateFrom(campaign()))).not.toHaveProperty('status')
  })
})

describe('CampaignForm binds tags', () => {
  const src = readFileSync(join(__dirname, '..', 'components', 'CampaignForm.vue'), 'utf8')
  const field = () =>
    (src.match(/<CatalogueSelect\b[\s\S]*?\/?>/g) ?? []).find(t => t.includes('catalogue="tag"')) ?? ''

  it('binds the tags through CatalogueSelect as a multiple tag field', () => {
    expect(field()).toMatch(/\bmultiple\b/)
    expect(field()).toMatch(/v-model="form\.tags"/)
  })

  it('loads the tag catalogue for the field to read', () => {
    expect(src).toMatch(/ensureLoaded\(\s*\[[^\]]*'tag'[^\]]*\]/)
  })
})

describe('the campaign profile names its tags', () => {
  const mountHeader = (c: CampaignDetail) => mountSuspended(CampaignProfile, { props: { campaign: c } })

  it('renders each tag by name under a Tags label', async () => {
    const text = (await mountHeader(campaign({ tags: [URGENT, DONOR] }))).text()
    expect(text).toContain('Tags')
    expect(text).toContain('Urgent')
    expect(text).toContain('Donor')
  })

  it('renders no Tags band when the campaign has none', async () => {
    expect((await mountHeader(campaign())).text()).not.toContain('Tags')
  })
})

describe('the campaigns list filters by tag', () => {
  const lastParams = () => getMock.mock.calls.at(-1)![1] as Record<string, unknown>

  it('sends the chosen tags as tagIds', async () => {
    const store = useCampaignsListStore()
    store.tagIds = ['t-urgent', 't-donor']
    await store.fetch()
    expect(lastParams().tagIds).toEqual(['t-urgent', 't-donor'])
  })

  it('omits tagIds when no tag is chosen', async () => {
    await useCampaignsListStore().fetch()
    expect(lastParams()).not.toHaveProperty('tagIds')
  })

  it('counts a chosen tag as an active filter', () => {
    const store = useCampaignsListStore()
    store.tagIds = ['t-urgent']
    expect(store.hasActiveFilters).toBe(true)
  })

  it('clears the tags on reset', async () => {
    const store = useCampaignsListStore()
    store.tagIds = ['t-urgent']
    await store.resetFilters()
    expect(store.tagIds).toEqual([])
    expect(lastParams()).not.toHaveProperty('tagIds')
  })

  // The bar holds search and Status; the tag filter lives in the Filters popover (desktop) and sheet (phone).
  describe('the list filters', () => {
    const source = (file: string) => readFileSync(join(__dirname, '..', 'components', file), 'utf8')
    const popover = source('CampaignFilters.vue')
    const sheet = source('CampaignFiltersSheet.vue')

    it('offers a tag filter bound to the draft', () => {
      expect(popover).toMatch(/v-model="draft\.tagIds"[\s\S]*?:items="tagFilterItems"/)
      // List rows carry no tags, so nothing on screen can name a retired tag still selected (as on partners).
      for (const src of [popover, sheet]) {
        expect(src).toMatch(/cat\.optionsForFilter\('tag', draft\.tagIds, \[\]\)/)
        expect(src).not.toMatch(/campaigns\.items\.flatMap\(\(row\) => row\.tags\)/)
      }
    })

    it('loads the tag catalogue for the filter', () => {
      for (const src of [popover, sheet]) expect(src).toMatch(/ensureLoaded\(\[[^\]]*'tag'[^\]]*\]\)/)
    })
  })
})
