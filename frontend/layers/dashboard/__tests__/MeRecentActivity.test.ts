import { describe, expect, it, vi, beforeEach } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { defineComponent, h } from 'vue'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'

const getMock = vi.hoisted(() => vi.fn())
const hasPermission = vi.hoisted(() => vi.fn((_p: string) => true))

mockNuxtImport('useApi', () => () => ({ get: getMock }))

vi.mock('~~/layers/identity/composables/useMyAccess', () => ({
  useMyAccess: () => ({ id: { value: 'u1' }, hasPermission }),
}))
vi.mock('~~/layers/shared/composables/useAppFormatters', () => ({
  useAppFormatters: () => ({ timeAgo: () => '2h ago' }),
}))

import MeRecentActivity from '~~/layers/dashboard/components/MeRecentActivity.vue'

const AppCard = defineComponent({ setup: (_, { slots }) => () => h('div', slots.default?.()) })
const AppEmptyState = defineComponent({ props: { title: String }, setup: p => () => h('div', { class: 'empty' }, p.title) })
const USkeleton = defineComponent({ setup: () => () => h('div', { class: 'skeleton' }) })

const page = { items: [{ id: 'a', entityType: 'Tasks', entityId: 't', entityName: 'Fix contacts', action: 'closed', description: '', occurredOnUtc: 'x', actor: { id: 'u1', name: 'Me' } }], page: 1, pageSize: 5, totalCount: 1, totalPages: 1 }

describe('MeRecentActivity', () => {
  beforeEach(() => { getMock.mockReset(); hasPermission.mockReturnValue(true); getMock.mockResolvedValue(page) })

  it('fetches the feed scoped to the current user and lists rows', async () => {
    const w = mount(MeRecentActivity, { global: { stubs: { AppCard, AppEmptyState, USkeleton } } })
    await flushPromises()
    expect(getMock).toHaveBeenCalledWith('/api/interactions', { actorUserId: 'u1', pageSize: 5 }, { forbidden: 'soft' })
    expect(w.text()).toContain('Fix contacts')
  })

  it('renders nothing without srm:interactions.read', async () => {
    hasPermission.mockReturnValue(false)
    const w = mount(MeRecentActivity, { global: { stubs: { AppCard, AppEmptyState, USkeleton } } })
    await flushPromises()
    expect(getMock).not.toHaveBeenCalled()
    expect(w.text()).toBe('')
  })
})
