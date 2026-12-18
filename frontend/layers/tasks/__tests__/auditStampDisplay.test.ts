// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true }))
mockNuxtImport('useApi', () => () => ({ get: vi.fn().mockResolvedValue([]) }))

import CampaignProfile from '~~/layers/campaigns/components/CampaignProfile.vue'

/** The id an interceptor stamps into `createdBy`. Never belongs on a screen. */
const AUDIT_ID = 'c0f82899-2915-4877-b2fa-4fa41f8162e8'

/**
 * The campaign's record line lives in its profile (Overview is gone). Panels are
 * stubbed in case a strip joins the table: each fetches, and none is this test's
 * subject.
 */
const PANEL_STUBS = [
  'NotesPanel',
  'DocumentsPanel',
  'TaskAuditTrailPanel',
  'CampaignAuditTrailPanel',
  'CampaignProjectsPanel',
  'CampaignPartnersPanel',
  'AppEmptyState',
].reduce<Record<string, { template: string }>>((acc, name) => {
  acc[name] = { template: '<div />' }
  return acc
}, {})

function campaign(overrides: Record<string, unknown> = {}) {
  return {
    id: 'c1',
    name: 'Winter Appeal',
    description: 'Blankets and fuel.',
    campaignType: { id: 'ct1', name: 'Seasonal', code: null },
    status: { id: 'Active', name: 'Active', code: null },
    startDate: '2026-01-01',
    endDate: '2026-03-01',
    manager: null,
    tags: [],
    createdOnUtc: '2026-07-29T01:12:29.20002+00:00',
    createdBy: AUDIT_ID,
    lastModifiedOnUtc: '2026-08-04T21:28:52.526183+00:00',
    lastModifiedBy: AUDIT_ID,
    ...overrides,
  }
}

/**
 * The task's footer moved into `TaskPane` (its own test carries the same
 * rules); the campaign strip keeps the table shape so another strip can join.
 */
const STRIPS = [
  ['campaign', CampaignProfile, 'campaign', campaign],
] as const

function mountStrip(component: unknown, prop: string, record: Record<string, unknown>) {
  setActivePinia(createPinia())
  return mountSuspended(component as never, {
    props: { [prop]: record, writable: true } as never,
    global: { stubs: PANEL_STUBS },
  })
}

beforeEach(() => {
  setActivePinia(createPinia())
})

describe.each(STRIPS)('%s record line audit stamps', (_kind, component, prop, make) => {
  it('shows when the record was created', async () => {
    const wrapper = await mountStrip(component, prop, make())

    // 29/07/2026, per the app's en-AU date format.
    expect(wrapper.text()).toContain('Created')
    expect(wrapper.text()).toContain('29/07/2026')
  })

  it('shows no identifier beside the timestamps', async () => {
    const wrapper = await mountStrip(component, prop, make())

    // The assertion this change exists for. A timestamp-only assertion passes
    // while the GUID sits next to it — which is exactly the state removed here,
    // since the footer rendered `date · id` and the date half never changed.
    expect(wrapper.text()).not.toContain(AUDIT_ID)
  })

  it('says a never-modified record has not been edited since', async () => {
    const wrapper = await mountStrip(
      component,
      prop,
      make({
        lastModifiedOnUtc: null,
        lastModifiedBy: null,
      }),
    )

    expect(wrapper.text()).toContain('Not edited since')
  })
})
