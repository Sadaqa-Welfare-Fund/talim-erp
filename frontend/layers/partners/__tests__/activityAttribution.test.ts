// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import PartnerAuditTrailPanel from '~~/layers/partners/components/PartnerAuditTrailPanel.vue'
import ContactAuditTrailPanel from '~~/layers/contacts/components/ContactAuditTrailPanel.vue'
import CampaignAuditTrailPanel from '~~/layers/campaigns/components/CampaignAuditTrailPanel.vue'
import ProjectAuditTrailPanel from '~~/layers/projects/components/ProjectAuditTrailPanel.vue'
import TaskAuditTrailPanel from '~~/layers/tasks/components/TaskAuditTrailPanel.vue'

const ACTOR_ID = 'c0f82899-2915-4877-b2fa-4fa41f8162e8'

/** An entry as `/activity` returns it: the actor named, the audit column raw. */
function entry(overrides: Record<string, unknown> = {}) {
  return {
    id: 'a1',
    action: 'Suspended',
    description: 'Partner suspended.',
    occurredOnUtc: '2026-07-27T23:50:53.049751+00:00',
    actor: { id: ACTOR_ID, name: 'Felipe A' },
    createdBy: ACTOR_ID,
    ...overrides,
  }
}

function page(items: Record<string, unknown>[]) {
  return { items, page: 1, pageSize: 5, totalCount: items.length, totalPages: 1 }
}

/**
 * All five, so a fix applied to one trail and not the others fails here.
 * The panels differ only in which record they load.
 */
const PANELS = [
  ['partner', PartnerAuditTrailPanel, { partnerId: 'p1' }],
  ['contact', ContactAuditTrailPanel, { contactId: 'c1' }],
  ['campaign', CampaignAuditTrailPanel, { campaignId: 'c1' }],
  ['project', ProjectAuditTrailPanel, { projectId: 'p1' }],
  ['task', TaskAuditTrailPanel, { taskId: 't1' }],
] as const

// The two panels take differently-named ids, so the table holds a union of prop
// shapes and `mount` cannot narrow it — the cast buys nothing but silence here,
// and each entry's props are checked by the panel it is paired with.
async function mountPanel(component: unknown, props: Record<string, unknown>) {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(component as never, { props } as never)
  await flushPromises()
  return wrapper
}

beforeEach(() => {
  getMock.mockReset()
})

describe.each(PANELS)('%s audit trail attribution', (_kind, component, props) => {
  it('names the person who acted', async () => {
    getMock.mockResolvedValue(page([entry()]))

    const wrapper = await mountPanel(component, props)

    expect(wrapper.text()).toContain('Felipe A')
  })

  it('never shows the identifier in the attribution', async () => {
    getMock.mockResolvedValue(page([entry()]))

    const wrapper = await mountPanel(component, props)

    // The regression this change exists for. Asserting the name alone would
    // pass while the panel rendered `createdBy` beside it — both fields name
    // the same person, and the trail spent a release printing the GUID one.
    expect(wrapper.text()).not.toContain(ACTOR_ID)
  })

  it('renders no attribution line when nobody was recorded', async () => {
    getMock.mockResolvedValue(page([entry({ actor: null, createdBy: null })]))

    const wrapper = await mountPanel(component, props)

    // Old entries carry no actor and never will. Omitted rather than
    // placeheld — an explicit decision in `partner-audit-trail`.
    expect(wrapper.text()).not.toContain('By ')
  })

  it('handles a mixed page, attributing only what carries an actor', async () => {
    getMock.mockResolvedValue(page([
      entry({ id: 'new', actor: { id: ACTOR_ID, name: 'Felipe A' }, createdBy: ACTOR_ID }),
      entry({ id: 'old', actor: null, createdBy: null }),
    ]))

    const wrapper = await mountPanel(component, props)

    // The trail is mixed from here on: the backend began resolving actors and
    // did not backfill, which is the honest answer for acts nobody recorded.
    const text = wrapper.text()
    expect(text).toContain('Felipe A')
    expect(text).not.toContain(ACTOR_ID)
    expect(text.match(/By /g) ?? []).toHaveLength(1)
  })

  it('renders the entries in the order the API returned them', async () => {
    getMock.mockResolvedValue(page([
      entry({ id: 'e1', action: 'Suspended' }),
      entry({ id: 'e2', action: 'ProfileUpdated' }),
      entry({ id: 'e3', action: 'Created' }),
    ]))

    const wrapper = await mountPanel(component, props)

    // Newest first is the API's order; the trail is read for the sequence.
    const items = wrapper.findAll('[data-slot="item"]').map((i) => i.text())
    expect(items).toHaveLength(3)
    expect(items[0]).toContain('Suspended')
    expect(items[1]).toContain('Profile Updated')
    expect(items[2]).toContain('Created')
  })
})
