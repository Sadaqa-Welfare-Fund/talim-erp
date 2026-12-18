// @vitest-environment nuxt
/**
 * CampaignIdentity — what the campaign is and what can be done to it: icon, name, status and
 * type, and the manager's actions. It heads the rail on a desktop and the page on a phone
 * (`compact`), where it also carries the run (the About tab holds the rest) and moves the status
 * change behind the More button, into a sheet.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { defineComponent } from 'vue'

const canManage = vi.hoisted(() => ({ value: true }))
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: async () => ({}) }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => canManage.value, id: { value: 'u1' } }))

import CampaignIdentity from '~~/layers/campaigns/components/CampaignIdentity.vue'
import type { CampaignDetail } from '~~/layers/campaigns/types/campaign'

function campaign(overrides: Partial<CampaignDetail> = {}): CampaignDetail {
  return {
    id: 'c1',
    name: 'Ramadan Appeal 2027',
    campaignType: { id: 'ct1', name: 'Seasonal appeal', code: null },
    startDate: '2027-01-15T00:00:00',
    endDate: '2027-01-29T00:00:00',
    status: { id: 'Draft', name: 'Draft', code: null },
    manager: { id: 'u1', name: 'Felipe Assis' },
    createdOnUtc: '2026-12-01T09:00:00Z',
    description: null,
    tags: [],
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

const StatusActions = defineComponent({
  name: 'CampaignStatusActions',
  props: { campaign: Object, sheet: Boolean },
  template: '<div />',
})

const mountIdentity = (c: CampaignDetail, compact = false) =>
  mountSuspended(CampaignIdentity, { props: { campaign: c, compact }, global: { stubs: { CampaignStatusActions: StatusActions } } })

beforeEach(() => {
  canManage.value = true
})

describe('CampaignIdentity', () => {
  it('names the campaign with its status and type', async () => {
    const w = await mountIdentity(campaign())
    expect(w.find('h2').text()).toBe('Ramadan Appeal 2027')
    expect(w.text()).toContain('Draft')
    expect(w.text()).toContain('Seasonal appeal')
  })

  it('marks an archived campaign with a banner', async () => {
    const archived = campaign({ status: { id: 'Archived', name: 'Archived', code: null } })
    expect((await mountIdentity(archived)).find('[data-test="archived-banner"]').exists()).toBe(true)
    expect((await mountIdentity(campaign())).find('[data-test="archived-banner"]').exists()).toBe(false)
  })

  it('gives a manager the edit form and the status menu', async () => {
    const w = await mountIdentity(campaign())
    expect(w.find('a[href="/campaigns/c1/edit"]').text()).toContain('Edit campaign')
    expect(w.findComponent(StatusActions).props('sheet')).toBe(false)
  })

  it('gives a reader no actions', async () => {
    canManage.value = false
    const w = await mountIdentity(campaign())
    expect(w.find('a[href="/campaigns/c1/edit"]').exists()).toBe(false)
    expect(w.findComponent(StatusActions).exists()).toBe(false)
  })

  it('leaves the run to the profile on a desktop', async () => {
    expect((await mountIdentity(campaign())).find('[data-test="campaign-run"]').exists()).toBe(false)
  })

  it('carries the run on a phone, with the status change in a sheet', async () => {
    const w = await mountIdentity(campaign(), true)
    expect(w.find('[data-test="campaign-run"]').exists()).toBe(true)
    expect(w.findComponent(StatusActions).props('sheet')).toBe(true)
    expect(w.find('a[href="/campaigns/c1/edit"]').attributes('aria-label')).toBe('Edit campaign')
  })
})
