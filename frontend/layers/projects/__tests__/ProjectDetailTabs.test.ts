// @vitest-environment nuxt
/**
 * The project detail tabs: Overview (the project's facts, `ProjectProfile`) first and opened on
 * every screen size, then the work done on the project — Tasks, Notes, Documents, Audit trail.
 * The rail lost the facts to Overview because the lifecycle stepper takes its room.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { defineComponent } from 'vue'

const granted = vi.hoisted(() => ({ perms: new Set<string>() }))
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: async () => ({}) }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: (p: string) => granted.perms.has(p), id: { value: 'u1' } }))

import ProjectDetailTabs from '~~/layers/projects/components/ProjectDetailTabs.vue'
import type { ProjectDetail } from '~~/layers/projects/types/project'

const ALL = ['srm:tasks.read', 'srm:notes.read', 'srm:documents.read', 'srm:projects.manage']

const project = {
  id: 'pr1',
  title: 'Solar boreholes, Kanem villages',
  status: { id: 'InProgress', name: 'In progress', code: null },
  isPaused: false,
} as ProjectDetail

const TabsStub = defineComponent({
  name: 'UTabs',
  props: { items: { type: Array, default: () => [] }, defaultValue: { type: String, default: undefined } },
  template: '<div><slot name="overview" /></div>',
})

const Profile = defineComponent({ name: 'ProjectProfile', props: { project: Object, compact: Boolean }, template: '<div />' })
const Lifecycle = defineComponent({ name: 'ProjectLifecycleCard', props: { project: Object }, template: '<div />' })

async function mountTabs(compact = false) {
  const w = await mountSuspended(ProjectDetailTabs, {
    props: { project, compact },
    global: { stubs: { UTabs: TabsStub, ProjectProfile: Profile, ProjectLifecycleCard: Lifecycle } },
  })
  const tabs = w.findComponent(TabsStub)
  return {
    w,
    values: () => (tabs.props('items') as { value: string }[]).map((i) => i.value),
    opened: () => tabs.props('defaultValue'),
  }
}

beforeEach(() => {
  granted.perms = new Set(ALL)
})

describe('ProjectDetailTabs', () => {
  it('leads with Overview, then the work on the project', async () => {
    expect((await mountTabs()).values()).toEqual(['overview', 'tasks', 'notes', 'documents', 'audit'])
  })

  it('opens on Overview', async () => {
    expect((await mountTabs()).opened()).toBe('overview')
  })

  it('keeps Overview for a reader who may see none of the work tabs but one', async () => {
    granted.perms = new Set(['srm:notes.read'])
    const t = await mountTabs()
    expect(t.values()).toEqual(['overview', 'notes'])
    expect(t.opened()).toBe('overview')
  })

  it('opens Overview with the lifecycle on a phone, where there is no rail', async () => {
    const { w } = await mountTabs(true)
    expect(w.findComponent(Lifecycle).exists()).toBe(true)
    expect(w.findComponent(Profile).props('compact')).toBe(true)
  })

  it('leaves the lifecycle to the rail on a desktop', async () => {
    const { w } = await mountTabs()
    expect(w.findComponent(Lifecycle).exists()).toBe(false)
  })
})
