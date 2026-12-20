// @vitest-environment nuxt
/**
 * The campaign detail tabs hold the WORK done under the campaign — Projects, Tasks, Notes,
 * Documents, Audit trail. Its facts moved into `CampaignProfile`, beside the tabs on a desktop,
 * so Overview is gone and Projects opens first. On a phone (`profile`) the facts come back as an
 * About tab, opened first.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { defineComponent } from 'vue'

const granted = vi.hoisted(() => ({ perms: new Set<string>() }))
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: async () => ({}) }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: (p: string) => granted.perms.has(p), id: { value: 'u1' } }))

import CampaignDetailTabs from '~~/layers/campaigns/components/CampaignDetailTabs.vue'
import type { CampaignDetail } from '~~/layers/campaigns/types/campaign'

const ALL = ['srm:tasks.read', 'srm:notes.read', 'srm:documents.read', 'srm:campaigns.manage']

const campaign = {
  id: 'c1',
  name: 'Ramadan Appeal 2027',
  status: { id: 'Draft', name: 'Draft', code: null },
} as CampaignDetail

const TabsStub = defineComponent({
  name: 'UTabs',
  props: { items: { type: Array, default: () => [] }, defaultValue: { type: String, default: undefined } },
  template: '<div />',
})

async function mountTabs(profile = false) {
  const w = await mountSuspended(CampaignDetailTabs, { props: { campaign, profile }, global: { stubs: { UTabs: TabsStub } } })
  const tabs = w.findComponent(TabsStub)
  return {
    values: () => (tabs.props('items') as { value: string }[]).map((i) => i.value),
    opened: () => tabs.props('defaultValue'),
  }
}

beforeEach(() => {
  granted.perms = new Set(ALL)
})

describe('CampaignDetailTabs', () => {
  it('holds the work under the campaign, with no Overview', async () => {
    expect((await mountTabs()).values()).toEqual(['projects', 'tasks', 'notes', 'documents', 'audit'])
  })

  it('opens on Projects', async () => {
    expect((await mountTabs()).opened()).toBe('projects')
  })

  it('leads with an About tab on a phone, and opens on it', async () => {
    const t = await mountTabs(true)
    expect(t.values()).toEqual(['about', 'projects', 'tasks', 'notes', 'documents', 'audit'])
    expect(t.opened()).toBe('about')
  })
})
