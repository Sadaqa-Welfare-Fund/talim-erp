// @vitest-environment nuxt
/**
 * The project detail page. On a desktop a rail beside the tabs holds the identity, who delivers
 * the project and its tags; the rest of the facts live in the Overview tab. On a phone the identity
 * heads the page, and the Overview tab leaves out the run the identity already carries.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent } from 'vue'

const getMock = vi.hoisted(() => vi.fn())
const screen = vi.hoisted(() => ({ phone: false }))
const canManage = vi.hoisted(() => ({ value: true }))
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => canManage.value, id: { value: 'u1' } }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))

import ProjectPage from '~~/layers/projects/pages/projects/[id]/index.vue'

const PROJECT = {
  id: 'pr1',
  code: '2026-WAT-TCD-01',
  title: 'Solar boreholes, Kanem villages',
  status: { id: 'InProgress', name: 'In progress', code: null },
  partner: { id: 'p1', name: 'Sahel Water Trust' },
  campaign: null,
  isPaused: false,
  tags: [],
}

// Boolean props declared as such, so a bare `compact` reads as true as it does in the real component.
const Identity = defineComponent({ name: 'ProjectIdentity', props: { project: Object, compact: Boolean }, template: '<div data-stub="identity" />' })
const Profile = defineComponent({ name: 'ProjectProfile', props: { project: Object }, template: '<div />' })
const DeliveredBy = defineComponent({ name: 'ProjectDeliveredBy', props: { project: Object }, template: '<div data-stub="delivered-by" />' })
const Lifecycle = defineComponent({ name: 'ProjectLifecycleCard', props: { project: Object }, template: '<div data-stub="lifecycle" />' })
const Tags = defineComponent({ name: 'ProjectTags', props: { project: Object }, template: '<div data-stub="tags" />' })
const Tabs = defineComponent({ name: 'ProjectDetailTabs', props: { project: Object, compact: Boolean }, template: '<div />' })

async function mountPage() {
  const pinia = createPinia()
  setActivePinia(pinia)
  const w = await mountSuspended(ProjectPage, {
    global: { plugins: [pinia], stubs: { ProjectIdentity: Identity, ProjectProfile: Profile, ProjectDeliveredBy: DeliveredBy, ProjectTags: Tags, ProjectLifecycleCard: Lifecycle, ProjectDetailTabs: Tabs } },
  })
  await flushPromises()
  return w
}

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue(PROJECT)
  screen.phone = false
  canManage.value = true
})

describe('project detail page on a desktop', () => {
  it('puts the identity, who delivers it and its tags in a rail beside the tabs', async () => {
    const w = await mountPage()
    const rail = w.find('[data-test="project-rail"]')
    expect(rail.findComponent(Identity).props('compact')).toBeFalsy()
    expect(rail.findComponent(DeliveredBy).exists()).toBe(true)
    expect(rail.findComponent(Tags).exists()).toBe(true)
    expect(rail.findComponent(Profile).exists()).toBe(false)
    expect(w.findComponent(Tabs).props('compact')).toBeFalsy()
  })

  it('puts the lifecycle in the rail between the identity and who delivers it', async () => {
    const w = await mountPage()
    const rail = w.find('[data-test="project-rail"]').html()
    const at = (stub: string) => rail.indexOf(`data-stub="${stub}"`)
    expect(at('lifecycle')).toBeGreaterThan(at('identity'))
    expect(at('delivered-by')).toBeGreaterThan(at('lifecycle'))
    expect(at('tags')).toBeGreaterThan(at('delivered-by'))
  })

  it('puts Edit project at the top right of the page, outside the rail', async () => {
    const w = await mountPage()
    const actions = w.find('[data-test="project-page-actions"]')
    expect(actions.find('a[href="/projects/pr1/edit"]').text()).toContain('Edit project')
    expect(w.find('[data-test="project-rail"]').find('[data-test="project-page-actions"]').exists()).toBe(false)
  })

  it('offers a reader no edit', async () => {
    canManage.value = false
    expect((await mountPage()).find('[data-test="project-page-actions"]').exists()).toBe(false)
  })
})

describe('project detail page on a phone', () => {
  it('heads the page with the compact identity and compact tabs', async () => {
    screen.phone = true
    const w = await mountPage()
    expect(w.find('[data-test="project-rail"]').exists()).toBe(false)
    expect(w.findComponent(Identity).props('compact')).toBe(true)
    expect(w.findComponent(DeliveredBy).exists()).toBe(false)
    expect(w.findComponent(Tabs).props('compact')).toBe(true)
  })

  it('leaves the edit to the identity, beside the title', async () => {
    screen.phone = true
    expect((await mountPage()).find('[data-test="project-page-actions"]').exists()).toBe(false)
  })
})
