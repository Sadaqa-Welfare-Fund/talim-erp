// @vitest-environment nuxt
/**
 * ProjectProfile — the Overview tab: the run, the impact figures, who delivers it, Details
 * (manager, type, where, currency), Tags, About and a quiet record line. On a phone (`compact`)
 * the run is left out: it heads the page with the identity.
 */
import { describe, expect, it } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

import ProjectProfile from '~~/layers/projects/components/ProjectProfile.vue'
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

const mountProfile = (p: ProjectDetail, compact = false) =>
  mountSuspended(ProjectProfile, { props: { project: p, compact } })

describe('ProjectProfile', () => {
  it('shows the run', async () => {
    expect((await mountProfile(project())).find('[data-test="project-run"]').exists()).toBe(true)
  })

  it('leaves the run out on a phone, where it heads the page', async () => {
    expect((await mountProfile(project(), true)).find('[data-test="project-run"]').exists()).toBe(false)
  })

  it('says who delivers it', async () => {
    const by = (await mountProfile(project())).find('[data-test="project-delivered-by"]')
    expect(by.find('a[href="/partners/p1"]').exists()).toBe(true)
  })

  it('orders the sections run, impact, delivered by, details', async () => {
    const html = (await mountProfile(project())).html()
    const at = (t: string) => html.indexOf(`data-test="${t}"`)
    expect(at('project-run')).toBeLessThan(at('project-impact'))
    expect(at('project-impact')).toBeLessThan(at('project-delivered-by'))
    expect(at('project-delivered-by')).toBeLessThan(at('project-details'))
  })

  it('states the people it reaches and the units it targets', async () => {
    const impact = (await mountProfile(project())).find('[data-test="project-impact"]').text()
    expect(impact).toContain('9,600')
    expect(impact).toContain('People')
    expect(impact).toContain('12')
    expect(impact).toContain('Units')
  })

  it('marks an impact figure nobody recorded with a dash', async () => {
    const impact = (await mountProfile(project({ beneficiaryCount: null }))).find('[data-test="project-impact"]').text()
    expect(impact).toContain('—')
  })

  it('lists the manager, the type, where it runs and its currency', async () => {
    const details = (await mountProfile(project())).find('[data-test="project-details"]').text()
    expect(details).toContain('Bilal Haddad')
    expect(details).toContain('Water & sanitation')
    expect(details).toContain('Mao, Chad')
    expect(details).toContain('XAF')
    expect(details).toContain('0.00165')
  })

  it('says when no manager is assigned', async () => {
    const details = (await mountProfile(project({ manager: null }))).find('[data-test="project-details"]').text()
    expect(details).toContain('Not assigned')
  })

  it('names each tag, and shows no Tags when there are none', async () => {
    const tagged = project({ tags: [{ id: 't1', name: 'Water', code: null }, { id: 't2', name: 'Solar', code: null }] })
    const text = (await mountProfile(tagged)).text()
    expect(text).toContain('Water')
    expect(text).toContain('Solar')
    expect((await mountProfile(project())).text()).not.toContain('Tags')
  })

  it('shows the description under About, and no About when there is none', async () => {
    expect((await mountProfile(project({ description: 'Twelve boreholes.' }))).text()).toContain('Twelve boreholes.')
    expect((await mountProfile(project())).text()).not.toContain('About')
  })

  it('says a never-edited project has not been edited since it was created', async () => {
    const record = (await mountProfile(project())).find('[data-test="project-record"]').text()
    expect(record).toContain('Created 10/01/2026')
    expect(record).toContain('Not edited since')
  })

  it('names the last edit when there was one', async () => {
    const w = await mountProfile(project({ lastModifiedOnUtc: '2026-11-20T10:00:00Z' }))
    expect(w.find('[data-test="project-record"]').text()).toContain('Last edited 20/11/2026')
  })
})
