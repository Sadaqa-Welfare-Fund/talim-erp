// @vitest-environment nuxt
import { describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { defineComponent, h } from 'vue'

import InteractionFeed from '~~/layers/interactions/components/InteractionFeed.vue'
import InteractionEntry from '~~/layers/interactions/components/InteractionEntry.vue'
import type { InteractionEntry as Entry } from '~~/layers/interactions/types/interaction'

/**
 * The feed's rendering decisions: the day grouping, the time rail, the link gate
 * on an entry's subject and who acted.
 *
 * `useAppFormatters` is a Nuxt auto-import, so it is replaced with
 * `mockNuxtImport`. `useSrmAccess` is an explicit module import, so the module
 * itself is mocked. `canRead` is the subject of the entry cases and is set per
 * test.
 */
const canRead = vi.hoisted(() => vi.fn((_resource: string) => true))

vi.mock('~~/layers/shared/composables/useSrmAccess', async (importOriginal) => ({
  ...(await importOriginal<typeof import('~~/layers/shared/composables/useSrmAccess')>()),
  useSrmAccess: () => ({ canRead, canManage: () => false }),
}))

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: vi.fn() }))

mockNuxtImport('useAppFormatters', () => () => ({
  humanize: (s: string) => s.replace(/([A-Z])/g, ' $1').trim(),
  formatDateTime: () => '10/08/2026 14:32',
  formatDate: (d: Date) =>
    `${String(d.getDate()).padStart(2, '0')}-${String(d.getMonth() + 1).padStart(2, '0')}-${d.getFullYear()}`,
}))

/** NuxtLink is a Nuxt component; a stub that keeps `to` is all these assert on. */
const NuxtLink = defineComponent({
  props: { to: { type: String, required: true } },
  setup: (props, { slots }) => () => h('a', { href: props.to }, slots.default?.()),
})

let seq = 0
function entry(overrides: Partial<Entry> = {}): Entry {
  seq += 1
  return {
    id: `e${seq}`,
    entityType: 'Partners',
    entityId: 'p1',
    entityName: 'Acme Relief',
    action: 'ProfileUpdated',
    description: 'Partner profile updated (Name, Website).',
    occurredOnUtc: new Date().toISOString(),
    actor: { id: 'u1', name: 'Ana Silva' },
    ...overrides,
  } as Entry
}

function mountFeed(entries: Entry[]) {
  return mountSuspended(InteractionFeed, {
    props: { entries },
    global: { components: { InteractionEntry }, stubs: { NuxtLink } },
  })
}

function mountEntry(e: Entry) {
  return mountSuspended(InteractionEntry, { props: { entry: e }, global: { stubs: { NuxtLink } } })
}

/** A local-midday instant N days back, so the day bucket cannot straddle. */
function daysAgo(n: number): string {
  const d = new Date()
  d.setDate(d.getDate() - n)
  d.setHours(12, 0, 0, 0)
  return d.toISOString()
}

describe('InteractionFeed grouping', () => {
  it('groups entries under their day, newest day first', async () => {
    const wrapper = await mountFeed([
      entry({ occurredOnUtc: daysAgo(0) }),
      entry({ occurredOnUtc: daysAgo(0) }),
      entry({ occurredOnUtc: daysAgo(1) }),
      entry({ occurredOnUtc: daysAgo(5) }),
    ])

    const headings = wrapper.findAll('h3').map((el) => el.text())

    expect(headings).toHaveLength(3)
    expect(headings[0]).toBe('Today')
    expect(headings[1]).toBe('Yesterday')
    expect(headings[2]).toMatch(/^\d{2}-\d{2}-\d{4}$/)
  })

  /** "Today" says when relative to now; the full date says which day it was. */
  it('writes the full date beside each day heading', async () => {
    const day = new Date(daysAgo(0))
    const full = day.toLocaleDateString('en-GB', { weekday: 'long', day: 'numeric', month: 'long' })

    const wrapper = await mountFeed([entry({ occurredOnUtc: daysAgo(0) })])

    expect(wrapper.find('[data-test="interaction-day-date"]').text()).toBe(full)
  })

  it('counts the entries in each day', async () => {
    const wrapper = await mountFeed([
      entry({ occurredOnUtc: daysAgo(0) }),
      entry({ occurredOnUtc: daysAgo(0) }),
      entry({ occurredOnUtc: daysAgo(1) }),
    ])

    expect(wrapper.text()).toContain('2 actions')
    expect(wrapper.text()).toContain('1 action')
  })

  /**
   * Paging is offset-based over a merged stream, so a day can straddle a page
   * boundary. The page that continues it opens with the same heading rather than
   * the feed rearranging itself to keep days whole.
   */
  it('renders a day heading again on a page that continues that day', async () => {
    const wrapper = await mountFeed([
      entry({ occurredOnUtc: daysAgo(1) }),
      entry({ occurredOnUtc: daysAgo(1) }),
    ])

    expect(wrapper.findAll('h3').map((el) => el.text())).toEqual(['Yesterday'])
  })

  /**
   * A RUN, not a bucket: the server returns the page already sorted, so the
   * component preserves that order rather than re-sorting.
   */
  it('preserves the order the server sent rather than re-sorting', async () => {
    const wrapper = await mountFeed([
      entry({ occurredOnUtc: daysAgo(0), entityName: 'First' }),
      entry({ occurredOnUtc: daysAgo(2), entityName: 'Second' }),
      entry({ occurredOnUtc: daysAgo(0), entityName: 'Third' }),
    ])

    expect(wrapper.findAll('h3')).toHaveLength(3)
    expect(wrapper.text().indexOf('Second')).toBeLessThan(wrapper.text().indexOf('Third'))
  })

  it('renders nothing when the page is empty', async () => {
    expect((await mountFeed([])).findAll('h3')).toHaveLength(0)
  })
})

describe('InteractionEntry', () => {
  it('links the subject when the reader may open its module', async () => {
    canRead.mockReturnValue(true)

    const link = (await mountEntry(entry())).find('a')

    expect(link.exists()).toBe(true)
    expect(link.attributes('href')).toBe('/partners/p1')
    expect(link.text()).toBe('Acme Relief')
  })

  it('renders the subject as plain text when the reader may not open its module', async () => {
    canRead.mockReturnValue(false)

    const wrapper = await mountEntry(entry())

    expect(wrapper.find('a').exists()).toBe(false)
    expect(wrapper.text()).toContain('Acme Relief')
  })

  it('keeps an unnamed subject in the feed, without a link or an identifier', async () => {
    canRead.mockReturnValue(true)

    const wrapper = await mountEntry(entry({ entityName: null }))

    expect(wrapper.find('a').exists()).toBe(false)
    expect(wrapper.text()).toContain('Record unavailable')
    expect(wrapper.text()).not.toContain('p1')
    expect(wrapper.text()).toContain('Partner profile updated (Name, Website).')
  })

  it('names the module beside the subject, so the colour is not the only signal', async () => {
    canRead.mockReturnValue(true)

    expect((await mountEntry(entry())).find('[data-test="interaction-module"]').text()).toBe('Partner')
  })

  it('labels the action by deriving words from its code', async () => {
    canRead.mockReturnValue(true)

    expect((await mountEntry(entry({ action: 'AssessmentRatingRetracted' }))).text())
      .toContain('Assessment Rating Retracted')
  })

  /** The day heading carries the date, so the rail only needs the clock time. */
  it('puts the local clock time on the rail', async () => {
    canRead.mockReturnValue(true)
    const at = new Date()
    at.setHours(9, 5, 0, 0)

    const time = (await mountEntry(entry({ occurredOnUtc: at.toISOString() }))).find('time')

    expect(time.text()).toBe('09:05')
    expect(time.attributes('datetime')).toBe(at.toISOString())
  })

  it('names who acted, with their initials', async () => {
    canRead.mockReturnValue(true)

    const actor = (await mountEntry(entry({ actor: { id: 'u1', name: 'Ana Silva' } }))).find('[data-test="interaction-actor"]')

    expect(actor.text()).toContain('Ana Silva')
    expect(actor.text()).toContain('AS')
  })

  /** A row written outside a request carries no actor; it says so instead of leaving a gap. */
  it('says Automatic when the row carries no actor', async () => {
    canRead.mockReturnValue(true)

    const actor = (await mountEntry(entry({ actor: null }))).find('[data-test="interaction-actor"]')

    expect(actor.text()).toBe('Automatic')
  })
})
