// @vitest-environment nuxt
/**
 * ProjectIdentity — what the project is: icon, code, title, status, Delayed and priority, and the
 * edit. It heads the rail on a desktop and the page on a phone (`compact`), where it also carries
 * the run. The status actions and the pause live on the lifecycle's current step, not here.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { defineComponent } from 'vue'

const canManage = vi.hoisted(() => ({ value: true }))
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: async () => ({}) }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => canManage.value, id: { value: 'u1' } }))

import ProjectIdentity from '~~/layers/projects/components/ProjectIdentity.vue'
import type { ProjectDetail } from '~~/layers/projects/types/project'

function project(overrides: Partial<ProjectDetail> = {}): ProjectDetail {
  return {
    id: 'pr1',
    code: '2026-WAT-TCD-01',
    year: 2026,
    title: 'Solar boreholes, Kanem villages',
    projectType: { id: 'pt1', name: 'Water & sanitation', code: null },
    campaign: { id: 'c1', name: 'Clean Water for Kanem' },
    partner: { id: 'p1', name: 'Sahel Water Trust' },
    manager: { id: 'u2', name: 'Bilal Haddad' },
    country: { id: 'co1', name: 'Chad', code: 'TD' },
    priority: { id: 'High', name: 'High', code: null },
    status: { id: 'InProgress', name: 'In progress', code: null },
    isPaused: false,
    isDelayed: false,
    startDate: '2026-03-01T00:00:00',
    endDate: '2026-12-20T00:00:00',
    isOngoing: false,
    createdOnUtc: '2026-01-10T00:00:00Z',
    description: null,
    city: { id: 'ci1', name: 'Mao', code: null },
    currency: { id: 'cu1', name: 'CFA franc', code: 'XAF' },
    exchangeRateToBase: 0.00165,
    pauseReason: null,
    pausedBy: null,
    pausedOnUtc: null,
    targetQty: 12,
    beneficiaryCount: 9600,
    tags: [],
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

const paused = () => project({
  isPaused: true,
  pausedBy: { id: 'u1', name: 'Amina Yusuf' },
  pausedOnUtc: '2026-11-14T09:00:00Z',
  pauseReason: 'Pump parts held at customs in N\'Djamena',
})

const StatusActions = defineComponent({ name: 'ProjectStatusActions', props: { project: Object }, template: '<div />' })
const PauseActions = defineComponent({ name: 'ProjectPauseActions', props: { project: Object }, template: '<div />' })

const mountIdentity = (p: ProjectDetail, compact = false) =>
  mountSuspended(ProjectIdentity, {
    props: { project: p, compact },
    global: { stubs: { ProjectStatusActions: StatusActions, ProjectPauseActions: PauseActions } },
  })

beforeEach(() => {
  canManage.value = true
})

describe('ProjectIdentity', () => {
  it('names the project by title and code, with its status and priority', async () => {
    const w = await mountIdentity(project())
    expect(w.find('h2').text()).toBe('Solar boreholes, Kanem villages')
    expect(w.text()).toContain('2026-WAT-TCD-01')
    expect(w.text()).toContain('In progress')
    expect(w.text()).toContain('High priority')
  })

  it('flags a delayed project', async () => {
    expect((await mountIdentity(project({ isDelayed: true }))).text()).toContain('Delayed')
    expect((await mountIdentity(project())).text()).not.toContain('Delayed')
  })

  it('leaves the edit to the page header on a desktop', async () => {
    expect((await mountIdentity(project())).find('a[href="/projects/pr1/edit"]').exists()).toBe(false)
  })

  it('gives a reader no edit on a phone', async () => {
    canManage.value = false
    expect((await mountIdentity(project(), true)).find('a[href="/projects/pr1/edit"]').exists()).toBe(false)
  })

  it('says in words that the project is paused, from every tab', async () => {
    for (const compact of [false, true]) {
      expect((await mountIdentity(paused(), compact)).text()).toContain('Paused')
    }
    expect((await mountIdentity(project())).text()).not.toContain('Paused')
  })

  it('leaves the status actions and the pause to the lifecycle', async () => {
    for (const compact of [false, true]) {
      const w = await mountIdentity(paused(), compact)
      expect(w.findComponent(StatusActions).exists()).toBe(false)
      expect(w.findComponent(PauseActions).exists()).toBe(false)
      expect(w.find('[data-test="pause-card"]').exists()).toBe(false)
    }
  })

  it('leaves the run to the profile on a desktop', async () => {
    expect((await mountIdentity(project())).find('[data-test="project-run"]').exists()).toBe(false)
  })

  it('carries the run on a phone, with the edit as an icon', async () => {
    const w = await mountIdentity(project(), true)
    expect(w.find('[data-test="project-run"]').exists()).toBe(true)
    expect(w.find('a[href="/projects/pr1/edit"]').attributes('aria-label')).toBe('Edit project')
  })
})
