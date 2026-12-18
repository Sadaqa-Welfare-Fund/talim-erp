// @vitest-environment nuxt
/**
 * ProjectLifecycleCard — where the project is in its life, in the desktop rail: one row per step of the main
 * path, done steps dated and signed, the current one marked, and a rejected or cancelled project failing with
 * its reason on the step after the last it reached.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { defineComponent } from 'vue'

const getMock = vi.hoisted(() => vi.fn())
const canManage = vi.hoisted(() => ({ value: true }))
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => canManage.value, id: { value: 'u1' } }))

import ProjectLifecycleCard from '~~/layers/projects/components/ProjectLifecycleCard.vue'
import type { ProjectDetail, ProjectLifecycle } from '~~/layers/projects/types/project'

const amina = { id: 'u1', name: 'Amina Yusuf' }

const project = (status: string, pause: Partial<ProjectDetail> = {}) => ({
  id: 'pr1',
  title: 'Solar boreholes',
  status: { id: status, name: status, code: null },
  isPaused: false,
  pausedBy: null,
  pausedOnUtc: null,
  pauseReason: null,
  ...pause,
}) as ProjectDetail

const paused = () => project('InProgress', {
  isPaused: true,
  pausedBy: { id: 'u1', name: 'Amina Yusuf' },
  pausedOnUtc: '2026-11-14T09:00:00Z',
  pauseReason: 'Pump parts held at customs',
})

const StatusActions = defineComponent({ name: 'ProjectStatusActions', props: { project: Object }, template: '<div />' })
const PauseActions = defineComponent({ name: 'ProjectPauseActions', props: { project: Object }, template: '<div />' })

function answer(entries: [string, string][], reasons: Partial<ProjectLifecycle> = {}) {
  getMock.mockResolvedValue({
    entries: entries.map(([status, occurredOnUtc]) => ({ status, occurredOnUtc, actor: amina })),
    rejectionReason: null,
    cancellationReason: null,
    ...reasons,
  })
}

async function mount(status: string | ProjectDetail) {
  const p = typeof status === 'string' ? project(status) : status
  const w = await mountSuspended(ProjectLifecycleCard, {
    props: { project: p },
    global: { stubs: { ProjectStatusActions: StatusActions, ProjectPauseActions: PauseActions } },
  })
  await flushPromises()
  return w
}

const step = (w: Awaited<ReturnType<typeof mount>>, key: string) => w.find(`[data-step="${key}"]`)

beforeEach(() => {
  canManage.value = true
  getMock.mockReset()
  answer([])
})

describe('ProjectLifecycleCard', () => {
  it('reads the lifecycle of its project', async () => {
    await mount('Draft')
    expect(getMock).toHaveBeenCalledWith('/api/projects/pr1/lifecycle')
  })

  it('shows the five steps of the main path, in order, with their states', async () => {
    const w = await mount('Planned')
    expect(w.findAll('[data-step]').map((s) => s.attributes('data-state'))).toEqual(['done', 'done', 'current', 'upcoming', 'upcoming'])
    expect(w.findAll('[data-step]').map((s) => s.attributes('data-step'))).toEqual(['Draft', 'Proposal', 'Planned', 'InProgress', 'Completed'])
  })

  it('marks the current step for assistive tech', async () => {
    const w = await mount('Planned')
    expect(step(w, 'Planned').attributes('aria-current')).toBe('step')
    expect(step(w, 'Proposal').attributes('aria-current')).toBeUndefined()
  })

  it('counts the steps reached', async () => {
    expect((await mount('Planned')).text()).toContain('3 of 5')
    expect((await mount('Completed')).text()).toContain('5 of 5')
  })

  it('dates a done step and names who moved it', async () => {
    answer([['Proposal', '2026-02-10T09:00:00Z']])
    const text = step(await mount('Planned'), 'Proposal').text()
    expect(text).toContain('Submitted 10/02/2026')
    expect(text).toContain('Amina Yusuf')
  })

  it('says Done, undated, for a step the log does not hold', async () => {
    const proposal = step(await mount('Planned'), 'Proposal')
    expect(proposal.text()).toContain('Done')
    expect(proposal.text()).not.toContain('Submitted')
  })

  it('fails a rejected project on Planned, with the full reason', async () => {
    answer([['Proposal', '2026-02-10T09:00:00Z'], ['Rejected', '2026-02-20T09:00:00Z']], { rejectionReason: 'Budget is committed; resubmit for 2027.' })
    const w = await mount('Rejected')
    const failed = step(w, 'Planned')
    expect(failed.attributes('data-state')).toBe('failed')
    expect(failed.text()).toContain('Rejected')
    expect(failed.text()).toContain('Budget is committed; resubmit for 2027.')
    expect(failed.text()).toContain('Rejected 20/02/2026')
    expect(step(w, 'InProgress').text()).toContain('Not reached')
    expect(w.text()).toContain('Closed')
  })

  it('does not read the lifecycle again when the project changes but its status does not', async () => {
    const w = await mount('Proposal')
    getMock.mockClear()
    await w.setProps({ project: project('Proposal', { isPaused: true }) })
    await flushPromises()
    expect(getMock).not.toHaveBeenCalled()
  })

  it('reads the lifecycle again when the status moves', async () => {
    const w = await mount('Proposal')
    getMock.mockClear()
    await w.setProps({ project: project('Planned') })
    await flushPromises()
    expect(getMock).toHaveBeenCalledWith('/api/projects/pr1/lifecycle')
  })

  it('gives a manager the status actions and the pause on the current step', async () => {
    const current = step(await mount('InProgress'), 'InProgress')
    expect(current.findComponent(StatusActions).exists()).toBe(true)
    expect(current.findComponent(PauseActions).exists()).toBe(true)
  })

  it('gives a reader no actions', async () => {
    canManage.value = false
    const w = await mount('InProgress')
    expect(w.findComponent(StatusActions).exists()).toBe(false)
    expect(w.findComponent(PauseActions).exists()).toBe(false)
  })

  it('offers no actions once the project is completed', async () => {
    expect((await mount('Completed')).findComponent(StatusActions).exists()).toBe(false)
  })

  it('says on the current step who paused the project, when and why', async () => {
    const current = step(await mount(paused()), 'InProgress')
    const card = current.find('[data-test="pause-card"]')
    expect(card.text()).toContain('Paused 14/11/2026 by Amina Yusuf')
    expect(card.text()).toContain('Pump parts held at customs')
    expect(current.text()).toContain('Paused')
  })

  it('drops the parts of the pause nobody recorded', async () => {
    const card = (await mount(project('InProgress', { isPaused: true }))).find('[data-test="pause-card"]')
    expect(card.text()).toContain('Paused')
    expect(card.text()).not.toContain('by')
  })

  it('puts Resume in the pause card, out of the action row', async () => {
    const w = await mount(paused())
    expect(w.find('[data-test="pause-card"]').findComponent(PauseActions).exists()).toBe(true)
    expect(w.find('[data-test="lifecycle-actions"]').findComponent(PauseActions).exists()).toBe(false)
  })

  it('shows no pause card on a running project', async () => {
    expect((await mount('InProgress')).find('[data-test="pause-card"]').exists()).toBe(false)
  })
})
