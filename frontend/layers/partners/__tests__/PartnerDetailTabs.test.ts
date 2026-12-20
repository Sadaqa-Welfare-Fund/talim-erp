// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent, nextTick } from 'vue'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const perms = vi.hoisted(() => ({ value: [] as string[] }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (p: string) => perms.value.includes(p),
}))
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import PartnerDetailTabs from '~~/layers/partners/components/PartnerDetailTabs.vue'
import { flushPromises } from '@vue/test-utils'

/** The Overview, stubbed with its contract: the footprint it is handed, and "View all". */
const OverviewStub = defineComponent({
  name: 'PartnerOverview',
  props: { partner: Object, footprint: Object },
  emits: ['viewProjects'],
  template: `<div data-stub="PartnerOverview"><button data-test="stub-view-all" @click="$emit('viewProjects')" /></div>`,
})

/** Recent projects answer `total`; every other count answers 0. */
const recentTotal = vi.hoisted(() => ({ value: 0 }))

/**
 * Only the tab STRIP is under test here — which tabs a caller is offered, and
 * on which permission, and that only the open panel is mounted. The panels are
 * stubbed: `:unmount-on-hide` means UTabs mounts only the open one, and every one of them fetches, which would make this a test of
 * six other components.
 */
const PANEL_STUBS = [
  'PartnerDecisionSummary',
  'PartnerTags',
  'PartnerAssessmentScore',
  'PartnerOnboardingCard',
  'PartnerReach',
  'PartnerCompliancePanel',
  'PartnerPrimaryContactCard',
  'PartnerContactsPanel',
  'PartnerProjectsPanel',
  'PartnerTasksPanel',
  'NotesPanel',
  'DocumentsPanel',
  'PartnerAssessmentPanel',
  'PartnerBankAccountsPanel',
  'PartnerAuditTrailPanel',
  'AppEmptyState',
].reduce<Record<string, { template: string }>>((acc, name) => {
  acc[name] = { template: `<div data-stub="${name}" />` }
  return acc
}, {})

interface MenuItem { label: string, value: string, badge?: Record<string, unknown>, onSelect: () => void }

/**
 * THE MENU IS STUBBED so its `items` can be read as data — the real UDropdownMenu
 * renders them into a portal only while open (see PartnerStatusActions.test.ts).
 * The stub still renders its trigger, so the More button stays testable.
 */
const DropdownMenuStub = defineComponent({
  name: 'UDropdownMenu',
  props: { items: { type: Array, default: () => [] } },
  setup: (_props, { slots }) => () => slots.default?.(),
})

function partner(overrides: Record<string, unknown> = {}) {
  return {
    id: 'p1',
    name: 'Aid Co.',
    status: { id: 'Active', name: 'Active', code: null },
    partnerType: { id: 't-ngo', name: 'NGO', code: null },
    mouSigned: true,
    approvedForNewProjects: true,
    bankAccounts: [{ accountNo: '1' }],
    ...overrides,
  }
}

function mountTabs(overrides: Record<string, unknown> = {}, compact = false) {
  setActivePinia(createPinia())
  return mountSuspended(PartnerDetailTabs, {
    props: { partner: partner(overrides) as never, compact },
    global: { stubs: { ...PANEL_STUBS, PartnerOverview: OverviewStub, UDropdownMenu: DropdownMenuStub } },
  })
}

const tabLabels = async (w: ReturnType<typeof mountTabs>) =>
  (await w).findAll('[role="tab"]').map((t) => t.text())

const moreItems = (w: Awaited<ReturnType<typeof mountTabs>>) =>
  ((w.findComponent(DropdownMenuStub).props('items') ?? []) as (MenuItem | MenuItem[])[]).flat()

/** Invokes the More entry carrying `label`, as a click on it would. */
async function chooseMore(w: Awaited<ReturnType<typeof mountTabs>>, label: string) {
  const item = moreItems(w).find((i) => i.label === label)
  if (!item) throw new Error(`No "${label}" in More`)
  item.onSelect()
  await nextTick()
  await nextTick()
}

beforeEach(() => {
  perms.value = []
  recentTotal.value = 0
  getMock.mockReset()
  getMock.mockImplementation((url: string, params: Record<string, unknown>) =>
    Promise.resolve({
      items: [],
      page: 1,
      pageSize: params.pageSize,
      totalCount: url === '/api/projects' && params.pageSize === 3 ? recentTotal.value : 0,
      totalPages: 0,
    }))
})

describe('PartnerDetailTabs', () => {
  it('keeps the strip on one scrolling row at every width', async () => {
    perms.value = ['srm:partners.read']

    const w = await mountTabs()
    const list = w.find('[role="tablist"]')
    expect(list.classes()).toEqual(expect.arrayContaining(['flex-nowrap', 'overflow-x-auto']))
    expect(list.classes()).not.toContain('flex-wrap')
    // A trigger that shrinks truncates its label instead of overflowing the row.
    for (const tab of w.findAll('[role="tab"]'))
      expect(tab.classes()).toContain('shrink-0')
  })

  it('offers Overview as a real tab, not a placeholder', async () => {
    perms.value = ['srm:partners.read']

    // It led the strip as an empty state for the whole life of this page. The
    // key and the position are unchanged, so nobody's landing tab moved.
    const labels = (await tabLabels(mountTabs()))
    expect(labels[0]).toBe('Overview')
  })

  it('offers Compliance as a real tab, closing the strip', async () => {
    perms.value = ['srm:partners.read']

    const labels = (await tabLabels(mountTabs()))
    // Bank Accounts and Audit Trail, which followed it, moved into More.
    expect(labels.at(-1)).toBe('Compliance')
  })

  it('no longer offers Feedback', async () => {
    perms.value = ['srm:partners.read', 'srm:contacts.read', 'srm:notes.read']

    // It rendered an empty state and nothing else. Assessment answers the
    // question it was standing in for, with data that exists.
    expect((await tabLabels(mountTabs())).join(' ')).not.toContain('Feedback')
  })

  it('offers Assessment on the PARTNER permission, not the catalogue one', async () => {
    // The inverse of what this asserted while the tab listed catalogue rows.
    // The score endpoint returns the criteria WITH the figures behind
    // `srm:partners.read`, so an assessor needs no catalogue grant — and gating
    // on one hid the tab from exactly the callers it exists for.
    perms.value = ['srm:catalogues.read', 'srm:catalogues.manage']
    expect((await tabLabels(mountTabs()))).not.toContain('Assessment')

    perms.value = ['srm:partners.read']
    expect((await tabLabels(mountTabs()))).toContain('Assessment')
  })

  it('accepts manage alone for Assessment, as the other tabs do', async () => {
    // `canRead` is read OR manage — a manage-only caller is not locked out.
    perms.value = ['srm:partners.manage']
    expect((await tabLabels(mountTabs()))).toContain('Assessment')
  })

  it('names the tab in the singular', async () => {
    perms.value = ['srm:partners.read']

    // The subject, not a collection: one standing judgement of this partner,
    // which many ratings feed into. "Assessments" would name the evidence.
    const labels = (await tabLabels(mountTabs()))
    expect(labels).toContain('Assessment')
    expect(labels).not.toContain('Assessments')
  })

  it('opens on Overview and mounts only the open panel', async () => {
    perms.value = ['srm:partners.read', 'srm:partners.manage']
    const w = await mountTabs()

    expect(w.find('[data-stub="PartnerOverview"]').exists()).toBe(true)
    // The tags moved to the rail; Overview no longer carries them.
    expect(w.find('[data-stub="PartnerTags"]').exists()).toBe(false)
    // The audit trail fetches on mount; it must wait for its tab.
    expect(w.find('[data-stub="PartnerAuditTrailPanel"]').exists()).toBe(false)
  })

  it('switches panels when a tab is chosen, unmounting the one it leaves', async () => {
    perms.value = ['srm:partners.read', 'srm:partners.manage']
    const w = await mountTabs()

    const compliance = w.findAll('[role="tab"]').find((t) => t.text() === 'Compliance')!
    await compliance.trigger('mousedown', { button: 0 })

    expect(w.find('[data-stub="PartnerCompliancePanel"]').exists()).toBe(true)
    expect(w.find('[data-stub="PartnerOverview"]').exists()).toBe(false)
  })

  describe('Overview footprint', () => {
    it('hands the Overview the footprint, fetched once by the strip', async () => {
      perms.value = ['srm:partners.read', 'srm:projects.read', 'srm:contacts.read', 'srm:tasks.read']
      const w = await mountTabs()
      await flushPromises()

      const fp = w.findComponent(OverviewStub).props('footprint') as Record<string, unknown>
      expect(fp.delivered).toEqual({ status: 'ready', count: 0 })
      expect(fp.contacts).toEqual({ status: 'ready', count: 0 })
      expect(fp.openTasks).toEqual({ status: 'ready', count: 0 })
      expect(getMock).toHaveBeenCalledTimes(4)
    })

    it('asks only for what the tabs gate on — tasks on read OR manage', async () => {
      perms.value = ['srm:partners.read', 'srm:tasks.manage']
      await mountTabs()
      await flushPromises()

      expect(getMock.mock.calls.map(([url]) => url)).toEqual(['/api/tasks'])
    })

    it('opens the Projects tab from "View all"', async () => {
      perms.value = ['srm:partners.read', 'srm:projects.read']
      const w = await mountTabs()

      await w.find('[data-test="stub-view-all"]').trigger('click')
      await nextTick()

      const projects = w.findAll('[role="tab"]').find((t) => t.text().startsWith('Projects'))!
      expect(projects.attributes('data-state')).toBe('active')
      expect(w.find('[data-stub="PartnerProjectsPanel"]').exists()).toBe(true)
    })
  })

  describe('Projects badge', () => {
    const projectsTab = async () => {
      perms.value = ['srm:partners.read', 'srm:projects.read']
      const w = await mountTabs()
      await flushPromises()
      return w.findAll('[role="tab"]').find((t) => t.text().startsWith('Projects'))!
    }

    it('counts the partner\'s projects from the recent-projects answer', async () => {
      recentTotal.value = 7
      const tab = await projectsTab()

      expect(tab.text()).toBe('Projects7')
      expect(tab.find('[aria-label="7 projects"]').exists()).toBe(true)
      // The one recent-projects request, not a second for the badge.
      expect(getMock.mock.calls.filter(([url, p]) => url === '/api/projects' && p.pageSize === 3)).toHaveLength(1)
    })

    it('carries no badge at zero', async () => {
      recentTotal.value = 0
      expect((await projectsTab()).text()).toBe('Projects')
    })
  })

  describe('Compliance badge', () => {
    const complianceTab = async (overrides: Record<string, unknown>) =>
      (await mountTabs(overrides)).findAll('[role="tab"]').find((t) => t.text().startsWith('Compliance'))!

    it('carries no badge when the MoU is signed and the partner is approved', async () => {
      const tab = await complianceTab({})

      expect(tab.text()).toBe('Compliance')
    })

    it('counts one open item when only the MoU is unsigned', async () => {
      const tab = await complianceTab({ mouSigned: false })

      expect(tab.text()).toBe('Compliance1')
      expect(tab.find('[aria-label="1 compliance item pending"]').exists()).toBe(true)
    })

    it('counts one open item when only the approval is missing', async () => {
      const tab = await complianceTab({ approvedForNewProjects: false })

      expect(tab.text()).toBe('Compliance1')
    })

    it('counts both when neither is done', async () => {
      const tab = await complianceTab({ mouSigned: false, approvedForNewProjects: false })

      expect(tab.text()).toBe('Compliance2')
      expect(tab.find('[aria-label="2 compliance items pending"]').exists()).toBe(true)
    })
  })

  describe('More overflow', () => {
    const more = (w: Awaited<ReturnType<typeof mountTabs>>) => w.find('[data-test="tabs-more"]')

    it('takes Bank Accounts and Audit Trail out of the strip', async () => {
      perms.value = ['srm:partners.read', 'srm:partners.manage']

      const labels = await tabLabels(mountTabs())
      expect(labels).not.toContain('Bank Accounts')
      expect(labels).not.toContain('Audit Trail')
    })

    it('ends the strip with a More menu button', async () => {
      perms.value = ['srm:partners.read']
      const w = await mountTabs()

      const button = more(w)
      expect(button.exists()).toBe(true)
      expect(button.attributes('aria-haspopup')).toBe('menu')
      expect(button.text()).toContain('More')
      // Inside the tab list, after the last trigger.
      const list = w.find('[role="tablist"]')
      expect(list.find('[data-test="tabs-more"]').exists()).toBe(true)
      const html = list.html()
      expect(html.indexOf('data-test="tabs-more"')).toBeGreaterThan(html.lastIndexOf('role="tab"'))
    })

    it('holds Bank Accounts for a reader, and Audit Trail only on manage', async () => {
      perms.value = ['srm:partners.read']
      expect(moreItems(await mountTabs()).map((i) => i.label)).toEqual(['Bank Accounts'])

      perms.value = ['srm:partners.read', 'srm:partners.manage']
      expect(moreItems(await mountTabs()).map((i) => i.label)).toEqual(['Bank Accounts', 'Audit Trail'])
    })

    it('opens the chosen panel and marks More active', async () => {
      perms.value = ['srm:partners.read', 'srm:partners.manage']
      const w = await mountTabs()
      expect(more(w).attributes('data-active')).toBeUndefined()

      await chooseMore(w, 'Bank Accounts')

      expect(w.find('[data-stub="PartnerBankAccountsPanel"]').exists()).toBe(true)
      expect(w.find('[data-stub="PartnerOverview"]').exists()).toBe(false)
      expect(more(w).attributes('data-active')).toBe('true')
      // No strip trigger claims to be open.
      expect(w.findAll('[role="tab"]').some((t) => t.attributes('data-state') === 'active')).toBe(false)
    })

    it('mounts the audit trail only once it is chosen', async () => {
      perms.value = ['srm:partners.read', 'srm:partners.manage']
      const w = await mountTabs()
      expect(w.find('[data-stub="PartnerAuditTrailPanel"]').exists()).toBe(false)

      await chooseMore(w, 'Audit Trail')

      expect(w.find('[data-stub="PartnerAuditTrailPanel"]').exists()).toBe(true)
      expect(w.find('[data-stub="PartnerBankAccountsPanel"]').exists()).toBe(false)
    })

    it('hands back to the strip when a tab is chosen after an overflow item', async () => {
      perms.value = ['srm:partners.read', 'srm:partners.manage']
      const w = await mountTabs()
      await chooseMore(w, 'Bank Accounts')

      const overview = w.findAll('[role="tab"]').find((t) => t.text() === 'Overview')!
      await overview.trigger('mousedown', { button: 0 })

      expect(w.find('[data-stub="PartnerOverview"]').exists()).toBe(true)
      expect(w.find('[data-stub="PartnerBankAccountsPanel"]').exists()).toBe(false)
      expect(more(w).attributes('data-active')).toBeUndefined()
    })
  })

  describe('Bank Accounts badge', () => {
    const bank = async (overrides: Record<string, unknown>) => {
      const w = await mountTabs(overrides)
      return { w, item: moreItems(w).find((i) => i.label === 'Bank Accounts')! }
    }
    const flag = (w: Awaited<ReturnType<typeof mountTabs>>) =>
      w.find('[data-test="tabs-more"]').find('[aria-label="No bank account on file"]')

    it('flags an active, approved partner with no account to pay into — on the item and on More', async () => {
      const { w, item } = await bank({ bankAccounts: [] })

      // "!", not "1": beside "Bank Accounts" a figure reads as the account count.
      expect(item.badge).toMatchObject({ label: '!', color: 'warning', 'aria-label': 'No bank account on file' })
      // Folded into More, the warning must not disappear with the tab.
      expect(flag(w).exists()).toBe(true)
    })

    it('stays quiet once an account is on file', async () => {
      const { w, item } = await bank({})
      expect(item.badge).toBeUndefined()
      expect(flag(w).exists()).toBe(false)
    })

    it('stays quiet while the partner is not approved — nothing can be paid to it yet', async () => {
      const { w, item } = await bank({ bankAccounts: [], approvedForNewProjects: false })
      expect(item.badge).toBeUndefined()
      expect(flag(w).exists()).toBe(false)
    })

    it('stays quiet while the partner is not active', async () => {
      const { item } = await bank({ bankAccounts: [], status: { id: 'Draft', name: 'Draft', code: null } })

      expect(item.badge).toBeUndefined()
    })
  })

  describe('compact (phone)', () => {
    const RAIL = ['PartnerAssessmentScore', 'PartnerOnboardingCard', 'PartnerReach', 'PartnerTags']

    it('opens Overview with the rail blocks, in rail order, before the Overview content', async () => {
      perms.value = ['srm:partners.read']
      const html = (await mountTabs({}, true)).html()
      const order = [...RAIL, 'PartnerOverview'].map((s) => html.indexOf(`data-stub="${s}"`))

      expect(order.every((at) => at >= 0)).toBe(true)
      expect([...order].sort((a, b) => a - b)).toEqual(order)
    })

    it('keeps the rail blocks out of Overview on a desktop', async () => {
      perms.value = ['srm:partners.read']
      const w = await mountTabs()

      for (const s of RAIL)
        expect(w.find(`[data-stub="${s}"]`).exists()).toBe(false)
    })

    it('shows them only on Overview', async () => {
      perms.value = ['srm:partners.read']
      const w = await mountTabs({}, true)

      const compliance = w.findAll('[role="tab"]').find((t) => t.text() === 'Compliance')!
      await compliance.trigger('mousedown', { button: 0 })

      for (const s of RAIL)
        expect(w.find(`[data-stub="${s}"]`).exists()).toBe(false)
    })
  })
})
