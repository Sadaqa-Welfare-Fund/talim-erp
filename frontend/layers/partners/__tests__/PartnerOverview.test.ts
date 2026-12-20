// @vitest-environment nuxt
/**
 * PartnerOverview — the Overview tab, top to bottom: Footprint, the decision
 * summary, recent projects, Details, and the record footer. Presentational: the
 * figures arrive as a `PartnerFootprint` (see `usePartnerFootprint`).
 */
import { describe, expect, it } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

import PartnerOverview from '~~/layers/partners/components/PartnerOverview.vue'
import type { PartnerFootprint } from '~~/layers/partners/composables/usePartnerFootprint'
import type { PartnerDetail } from '~~/layers/partners/types/partner'
import { partnerDetail, ref_ } from './fixtures/partner-detail'

const READY: PartnerFootprint = {
  delivered: { status: 'ready', count: 1 },
  contacts: { status: 'ready', count: 0 },
  openTasks: { status: 'ready', count: 5 },
  recent: { status: 'ready', total: 1, items: [] },
}

const PROJECT = {
  id: 'pr1',
  code: '2027-APP-SOM-02',
  title: 'Mogadishu Ramadan Food Basket Distribution',
  status: { id: 'Draft', name: 'Draft' },
}

function mountOverview(p: Partial<PartnerDetail> = {}, footprint: Partial<PartnerFootprint> = {}) {
  return mountSuspended(PartnerOverview, {
    props: { partner: partnerDetail(p), footprint: { ...READY, ...footprint } },
    global: { stubs: { PartnerDecisionSummary: { template: '<div data-stub="decision" />' } } },
  })
}

const section = async (w: Awaited<ReturnType<typeof mountOverview>>, test: string) => w.find(`[data-test="${test}"]`)

describe('PartnerOverview', () => {
  it('orders the tab: footprint, decision summary, recent projects, details, record', async () => {
    const html = (await mountOverview()).html()
    const order = ['partner-footprint', 'data-stub="decision"', 'partner-recent-projects', 'partner-details', 'partner-record']
      .map((s) => html.indexOf(s))

    expect(order.every((i) => i >= 0)).toBe(true)
    expect([...order].sort((a, b) => a - b)).toEqual(order)
  })

  describe('Footprint', () => {
    it('shows the three figures with their labels', async () => {
      const fp = await section(await mountOverview(), 'partner-footprint')

      expect(fp.text()).toContain('Footprint')
      const figures = fp.findAll('[data-test="footprint-figure"]').map((f) => f.text())
      // DOM order is label then figure (a `dl`); the figure is drawn above it.
      expect(figures).toEqual(['Projects delivered1', 'Contacts0', 'Open tasks5'])
    })

    it('shows a skeleton while a figure loads — never a placeholder 0', async () => {
      const fp = await section(await mountOverview({}, { contacts: { status: 'loading' } }), 'partner-footprint')
      const contacts = fp.findAll('[data-test="footprint-figure"]')[1]!

      expect(contacts.find('[data-test="footprint-skeleton"]').exists()).toBe(true)
      expect(contacts.text()).toBe('Contacts')
    })

    it('shows a quiet dash for a figure that failed', async () => {
      const fp = await section(await mountOverview({}, { openTasks: { status: 'failed' } }), 'partner-footprint')

      expect(fp.findAll('[data-test="footprint-figure"]')[2]!.text()).toBe('Open tasks—')
    })

    it('leaves out a figure the caller may not read', async () => {
      const fp = await section(await mountOverview({}, { delivered: null, recent: null }), 'partner-footprint')

      expect(fp.text()).not.toContain('Projects delivered')
      expect(fp.findAll('[data-test="footprint-figure"]')).toHaveLength(2)
    })

    it('drops the section when no figure is readable', async () => {
      const w = await mountOverview({}, { delivered: null, contacts: null, openTasks: null, recent: null })

      expect((await section(w, 'partner-footprint')).exists()).toBe(false)
    })
  })

  describe('Projects', () => {
    it('is headed "Projects", not "Recent" — the rows are the first three by code, not by date', async () => {
      const heading = (await section(await mountOverview(), 'partner-recent-projects')).find('h3')

      expect(heading.text()).toBe('Projects')
    })

    it('links each row to its project, showing code · status and the title', async () => {
      const w = await mountOverview({}, { recent: { status: 'ready', total: 1, items: [PROJECT as never] } })
      const link = (await section(w, 'partner-recent-projects')).find('a[href="/projects/pr1"]')

      expect(link.exists()).toBe(true)
      expect(link.text()).toContain('2027-APP-SOM-02 · Draft')
      expect(link.text()).toContain('Mogadishu Ramadan Food Basket Distribution')
    })

    it('says so when the partner has no projects', async () => {
      const w = await mountOverview({}, { recent: { status: 'ready', total: 0, items: [] } })

      expect((await section(w, 'partner-recent-projects')).text()).toContain('No projects yet')
    })

    it('asks to open the Projects tab from "View all"', async () => {
      const w = await mountOverview()
      await w.find('[data-test="recent-projects-view-all"]').trigger('click')

      expect(w.emitted('viewProjects')).toHaveLength(1)
    })

    it('shows skeleton rows while loading', async () => {
      const w = await mountOverview({}, { recent: { status: 'loading' } })

      expect((await section(w, 'partner-recent-projects')).find('[aria-busy="true"]').exists()).toBe(true)
    })

    it('is absent without the projects permission', async () => {
      const w = await mountOverview({}, { delivered: null, recent: null })

      expect((await section(w, 'partner-recent-projects')).exists()).toBe(false)
    })
  })

  describe('Details', () => {
    it('lists type, countries and program areas', async () => {
      const details = await section(await mountOverview({
        countries: [ref_('c1', 'Afghanistan'), ref_('c2', 'Yemen')],
        servedProgramAreas: [ref_('pa1', 'Water'), ref_('pa2', 'Health')],
      }), 'partner-details')

      expect(details.text()).toContain('Type')
      expect(details.text()).toContain('NGO')
      expect(details.text()).toContain('Afghanistan, Yemen')
      expect(details.text()).toContain('Program areas')
      expect(details.text()).toContain('Water')
      expect(details.text()).toContain('Health')
    })

    it('lists the languages, saying they come from contacts', async () => {
      const details = await section(await mountOverview({ languages: [ref_('l1', 'Turkish')] }), 'partner-details')

      expect(details.text()).toContain('Turkish')
      expect(details.text()).toContain('from contacts')
    })

    it('states an empty language set rather than hiding it', async () => {
      const details = await section(await mountOverview(), 'partner-details')

      expect(details.text()).toContain('No languages recorded')
      expect(details.text()).toContain('from contacts')
    })

    it('shows the registered address line by line, dropping empty parts', async () => {
      const details = await section(await mountOverview({
        address: {
          line1: '12 St Street',
          line2: null,
          city: { id: 'ci-1', name: 'Sanaa', code: null },
          state: null,
          postalCode: '123123',
          country: ref_('c1', 'Yemen'),
        } as never,
      }), 'partner-details')

      const lines = details.findAll('[data-test="address-line"]').map((l) => l.text())
      expect(lines).toEqual(['12 St Street', 'Sanaa, 123123', 'Yemen'])
    })

    it('says so when there is no address', async () => {
      expect((await section(await mountOverview(), 'partner-details')).text()).toContain('No address on file')
    })

    it('holds nothing that lives on Compliance', async () => {
      const text = (await mountOverview({
        redFlags: [ref_('f1', 'Financial Irregularity')],
        approvedBy: { id: 'u1', name: 'Felipe A' },
        approvedOnUtc: '2026-03-12T00:00:00Z',
      })).text()

      expect(text).not.toContain('Financial Irregularity')
      expect(text).not.toContain('Approved for new projects')
      expect(text).not.toContain('Felipe A')
    })
  })

  describe('Record footer', () => {
    it('names the creator and says "Not edited since" when never edited', async () => {
      const record = await section(await mountOverview({
        createdOnUtc: '2026-12-01T12:00:00Z',
        createdBy: { id: 'u1', name: 'Amina Yusuf' },
      }), 'partner-record')

      expect(record.text()).toContain('Created 01/12/2026 by Amina Yusuf')
      expect(record.text()).toContain('Not edited since')
    })

    it('omits " by …" when the creator does not resolve', async () => {
      const record = await section(await mountOverview({ createdOnUtc: '2026-12-01T12:00:00Z', createdBy: null }), 'partner-record')

      expect(record.text()).toContain('Created 01/12/2026')
      expect(record.text()).not.toContain('by')
    })

    it('says when and by whom it was last edited, relatively', async () => {
      const record = await section(await mountOverview({
        lastModifiedOnUtc: new Date(Date.now() - 3 * 86_400_000).toISOString(),
        lastModifiedBy: { id: 'u2', name: 'Omar Haddad' },
      }), 'partner-record')

      expect(record.text()).toContain('Last edited 3d ago by Omar Haddad')
      expect(record.text()).not.toContain('Not edited since')
    })

    it('leaves the editor out when it does not resolve', async () => {
      const record = await section(await mountOverview({
        lastModifiedOnUtc: new Date(Date.now() - 3 * 86_400_000).toISOString(),
        lastModifiedBy: null,
      }), 'partner-record')

      expect(record.text()).toContain('Last edited 3d ago')
      expect(record.text()).not.toMatch(/ago by/)
    })
  })
})
