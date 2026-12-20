// @vitest-environment nuxt
/**
 * The four module wrappers around `RecordTagsCard`: each hands the card the record's tags, gates it on its own
 * module's manage permission, and saves through its own store's tags-only `setTags` — never the full update. A
 * reader sees the tags, but no empty section when there are none.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import type { Component } from 'vue'

const perms = vi.hoisted(() => ({ value: [] as string[] }))
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: vi.fn(), post: vi.fn(), put: vi.fn() }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: (p: string) => perms.value.includes(p), id: { value: 'u1' } }))

import RecordTagsCard from '~~/layers/catalogues/components/RecordTagsCard.vue'
import CampaignTags from '~~/layers/campaigns/components/CampaignTags.vue'
import ContactTags from '~~/layers/contacts/components/ContactTags.vue'
import PartnerTags from '~~/layers/partners/components/PartnerTags.vue'
import ProjectTags from '~~/layers/projects/components/ProjectTags.vue'
import { useCampaignStore } from '~~/layers/campaigns/stores/useCampaignStore'
import { useContactStore } from '~~/layers/contacts/stores/useContactStore'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { useProjectStore } from '~~/layers/projects/stores/useProjectStore'

const TAG = { id: 't1', name: 'Donor', code: null }

interface Case {
  name: string
  component: Component
  prop: string
  module: string
  subject: string
  record: Record<string, unknown>
  store: () => { setTags: (id: string, ids: string[]) => Promise<unknown> }
}

const cases: Case[] = [
  { name: 'campaign', component: CampaignTags, prop: 'campaign', module: 'campaigns', subject: 'Winter Appeal',
    record: { id: 'c1', name: 'Winter Appeal' }, store: useCampaignStore },
  { name: 'contact', component: ContactTags, prop: 'contact', module: 'contacts', subject: 'Amina Yusuf',
    record: { id: 'ct1', name: 'Amina Yusuf' }, store: useContactStore },
  { name: 'partner', component: PartnerTags, prop: 'partner', module: 'partners', subject: 'Acme Relief',
    record: { id: 'p1', name: 'Acme Relief' }, store: usePartnerStore },
  { name: 'project', component: ProjectTags, prop: 'project', module: 'projects', subject: 'Wells',
    record: { id: 'pr1', title: 'Wells' }, store: useProjectStore },
]

beforeEach(() => {
  perms.value = []
})

describe.each(cases)('$name tags wiring', (c) => {
  async function mountWrapper(tags: typeof TAG[]) {
    const pinia = createPinia()
    setActivePinia(pinia)
    const setTags = vi.spyOn(c.store(), 'setTags').mockResolvedValue({ isSuccess: true } as never)
    const wrapper = await mountSuspended(c.component, {
      props: { [c.prop]: { ...c.record, tags } },
      global: { plugins: [pinia] },
    })
    return { wrapper, setTags }
  }

  it('hands the card the tags, the colour and the name', async () => {
    perms.value = [`srm:${c.module}.manage`]
    const { wrapper } = await mountWrapper([TAG])

    const card = wrapper.findComponent(RecordTagsCard)
    expect(card.props('tags')).toEqual([TAG])
    expect(card.props('entity')).toBe(c.name)
    expect(card.props('subject')).toBe(c.subject)
    expect(card.props('canManage')).toBe(true)
  })

  it('saves through the tags-only store action', async () => {
    perms.value = [`srm:${c.module}.manage`]
    const { wrapper, setTags } = await mountWrapper([TAG])

    await wrapper.findComponent(RecordTagsCard).props('save')(['t1', 't2'])

    expect(setTags).toHaveBeenCalledWith(c.record.id, ['t1', 't2'])
  })

  it('shows a reader the tags, read-only', async () => {
    const { wrapper } = await mountWrapper([TAG])

    expect(wrapper.findComponent(RecordTagsCard).props('canManage')).toBe(false)
  })

  it('shows a reader nothing when there are no tags', async () => {
    const { wrapper } = await mountWrapper([])

    expect(wrapper.findComponent(RecordTagsCard).exists()).toBe(false)
  })

  it('shows a manager the empty card, to add the first tag', async () => {
    perms.value = [`srm:${c.module}.manage`]
    const { wrapper } = await mountWrapper([])

    expect(wrapper.findComponent(RecordTagsCard).exists()).toBe(true)
  })
})
