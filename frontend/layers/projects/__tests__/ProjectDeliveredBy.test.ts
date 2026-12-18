// @vitest-environment nuxt
/**
 * ProjectDeliveredBy — the partner and the campaign that deliver the project, as links. Shown in
 * the desktop rail and again in the Overview tab.
 */
import { describe, expect, it } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

import ProjectDeliveredBy from '~~/layers/projects/components/ProjectDeliveredBy.vue'
import type { ProjectDetail } from '~~/layers/projects/types/project'

const project = (campaign: ProjectDetail['campaign']) => ({
  id: 'pr1',
  partner: { id: 'p1', name: 'Sahel Water Trust' },
  campaign,
}) as ProjectDetail

const mount = (p: ProjectDetail) => mountSuspended(ProjectDeliveredBy, { props: { project: p } })

describe('ProjectDeliveredBy', () => {
  it('links the partner and the campaign that deliver it', async () => {
    const by = (await mount(project({ id: 'c1', name: 'Clean Water for Kanem' }))).find('[data-test="project-delivered-by"]')
    expect(by.find('a[href="/partners/p1"]').text()).toContain('Sahel Water Trust')
    expect(by.find('a[href="/campaigns/c1"]').text()).toContain('Clean Water for Kanem')
  })

  it('says when no campaign is linked', async () => {
    const by = (await mount(project(null))).find('[data-test="project-delivered-by"]')
    expect(by.find('a[href^="/campaigns/"]').exists()).toBe(false)
    expect(by.text()).toContain('No campaign')
  })
})
