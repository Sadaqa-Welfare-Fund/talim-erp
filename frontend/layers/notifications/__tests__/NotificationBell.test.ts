import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { mount, flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

const perms = vi.hoisted(() => ({ value: ['notifications.access'] as string[] }))
const getMock = vi.hoisted(() => vi.fn())

mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (p: string) => perms.value.includes(p),
}))
mockNuxtImport('useApi', () => () => ({ get: getMock, post: vi.fn(), put: vi.fn() }))

import NotificationBell from '~~/layers/notifications/components/NotificationBell.vue'
import NotificationDropdown from '~~/layers/notifications/components/NotificationDropdown.vue'

function item(overrides: Record<string, unknown> = {}) {
  return {
    id: 'n1',
    subject: 'A task was assigned to you',
    body: 'You have been assigned the task "Task V6".',
    createdOnUtc: new Date().toISOString(),
    readAt: null,
    actionUrl: '/tasks/t1',
    ...overrides,
  }
}

function inbox(items: Record<string, unknown>[], unreadCount: number) {
  return {
    page: { items, page: 1, pageSize: 5, totalCount: items.length, totalPages: 1 },
    unreadCount,
  }
}

async function mountBell() {
  const pinia = createPinia()
  setActivePinia(pinia)
  const wrapper = mount(NotificationBell, {
    global: {
      plugins: [pinia],
      stubs: {
        UPopover: { template: '<div><slot /><slot name="content" /></div>' },
        NuxtLink: { template: '<a><slot /></a>' },
        // The trigger is a Nuxt UI ghost button; a plain <button> carries its aria-label here.
        UButton: { template: '<button type="button"><slot /></button>' },
      },
    },
  })
  await flushPromises()
  return wrapper
}

beforeEach(() => {
  perms.value = ['notifications.access']
  getMock.mockReset()
  getMock.mockResolvedValue(inbox([], 0))
})

describe('NotificationBell', () => {
  it('shows the server count even when it disagrees with the loaded rows', async () => {
    // One row, forty unread. Where the two agree the assertion cannot fail, and
    // counting the page is precisely the defect being guarded against.
    getMock.mockResolvedValue(inbox([item()], 40))

    const wrapper = await mountBell()

    expect(wrapper.text()).toContain('40')
  })

  it('caps the badge rather than widening the bell', async () => {
    getMock.mockResolvedValue(inbox([item()], 512))

    const wrapper = await mountBell()

    expect(wrapper.text()).toContain('99+')
  })

  it('renders no badge at zero', async () => {
    getMock.mockResolvedValue(inbox([], 0))

    const wrapper = await mountBell()

    // A badge reading "0" announces the absence of announcements.
    expect(wrapper.find('button').exists()).toBe(true)
    expect(wrapper.text()).not.toContain('0')
  })

  it('renders nothing at all without module access', async () => {
    perms.value = []

    const wrapper = await mountBell()

    // Absent, not disabled: a disabled bell advertises a feature the caller
    // cannot reach.
    expect(wrapper.find('button').exists()).toBe(false)
  })

  it('issues no request without module access', async () => {
    perms.value = []

    await mountBell()

    // The poll lives inside the gated component, so a reader never asks for an
    // answer they are not allowed.
    expect(getMock).not.toHaveBeenCalled()
  })
})

describe('NotificationDropdown', () => {
  // `unreadCount` defaults to a count of the rows actually unread, not
  // `rows.length`: the dropdown now mixes read and unread rows, and a test
  // exercising an all-read list needs the server's count to agree with that,
  // not assume every fixture row is unread.
  async function mountDropdown(rows: Record<string, unknown>[], unreadCount = rows.filter((r) => !r.readAt).length) {
    const pinia = createPinia()
    setActivePinia(pinia)
    getMock.mockResolvedValue(inbox(rows, unreadCount))
    const wrapper = mount(NotificationDropdown, {
      global: { plugins: [pinia], stubs: { NuxtLink: { template: '<a><slot /></a>' } } },
    })
    const { useNotificationsStore } = await import('~~/layers/notifications/stores/useNotificationsStore')
    await useNotificationsStore().fetchDropdown()
    await flushPromises()
    return wrapper
  }

  it('renders markup in the subject and the body as text', async () => {
    const wrapper = await mountDropdown([item({
      subject: 'Task <b>V6</b> assigned',
      body: 'You have been assigned <strong>Task V6</strong>.',
    })])

    // Never v-html, from any source: the stored body is plain text so there is
    // nothing to gain, and the realtime payload for the same notification may
    // carry email layout markup, so there is something to lose.
    //
    // Asserted as ELEMENTS, not by string-matching the serialised html. The
    // looser form failed the moment the subject also went into an aria-label,
    // where the same characters are an attribute value and nothing has been
    // parsed as markup. What matters is that no element was created.
    //
    // `<b>` and `<strong>`, deliberately NOT `<i>`: PrimeIcons renders every
    // icon as an `<i>`, so asserting that no `<i>` exists would fail against
    // three icons this component legitimately draws.
    expect(wrapper.find('b').exists()).toBe(false)
    expect(wrapper.find('strong').exists()).toBe(false)
    expect(wrapper.text()).toContain('Task <b>V6</b> assigned')
    expect(wrapper.text()).toContain('You have been assigned <strong>Task V6</strong>.')
  })

  it('leads each row with the body, not the repeated subject', async () => {
    const wrapper = await mountDropdown([
      item({ id: 'n1', body: 'You have been assigned the task "Task V6".' }),
      item({ id: 'n2', body: 'You have been assigned the task "Winter appeal".' }),
    ])

    // Every task assignment carries the same subject, so a list of subjects is
    // a list of identical lines. The body is what distinguishes them, and it
    // was being thrown away.
    expect(wrapper.text()).toContain('Task V6')
    expect(wrapper.text()).toContain('Winter appeal')
  })

  it('offers clearing a row without leaving the page', async () => {
    const wrapper = await mountDropdown([item({ id: 'n1' })])

    // Opening the record and clearing the row are different intents, and the
    // row used to conflate them: every click navigated away.
    const clear = wrapper.findAll('button')
      .find((b) => b.attributes('aria-label')?.startsWith('Mark as read'))

    expect(clear).toBeDefined()
  })

  it('offers a way to the full inbox', async () => {
    const wrapper = await mountDropdown([item()])

    expect(wrapper.text()).toContain('View all notifications')
  })

  it('says nothing has ever arrived, only when nothing has', async () => {
    const wrapper = await mountDropdown([])

    // Empty here means NEVER SENT, not "read". Zero rows and zero
    // `dropdownTotal` together are the only state that earns this copy.
    expect(wrapper.text()).toContain('No notifications yet')
  })

  it('shows read and unread rows together, not unread only', async () => {
    const wrapper = await mountDropdown([
      item({ id: 'n1', readAt: null, body: 'Unread body one' }),
      item({ id: 'n2', readAt: '2026-08-05T22:00:00Z', body: 'Read body two' }),
    ])

    expect(wrapper.text()).toContain('Unread body one')
    expect(wrapper.text()).toContain('Read body two')
  })

  it('does not show the empty state when every row is read', async () => {
    // Two notifications, both read, none unread: this is "caught up", not
    // "never received one", and the rows still belong on screen.
    const wrapper = await mountDropdown([
      item({ id: 'n1', readAt: '2026-08-05T22:00:00Z' }),
      item({ id: 'n2', readAt: '2026-08-05T22:00:00Z' }),
    ])

    expect(wrapper.text()).not.toContain('No notifications yet')
    expect(wrapper.text()).toContain('Task V6')
  })

  it('marks unread rows with a dot that read rows do not carry', async () => {
    const wrapper = await mountDropdown([
      item({ id: 'n1', readAt: null }),
      item({ id: 'n2', readAt: '2026-08-05T22:00:00Z' }),
    ])

    // The dot is the entire read/unread signal in the markup: present on the
    // unread row, absent on the read one.
    const rows = wrapper.findAll('li')
    expect(rows).toHaveLength(2)
    expect(rows[0]!.find('.bg-primary-500').exists()).toBe(true)
    expect(rows[1]!.find('.bg-primary-500').exists()).toBe(false)
  })

  it('offers no mark-as-read action on an already-read row', async () => {
    const wrapper = await mountDropdown([item({ id: 'n1', readAt: '2026-08-05T22:00:00Z' })])

    const clear = wrapper.findAll('button')
      .find((b) => b.attributes('aria-label')?.startsWith('Mark as read'))

    // A read row has nothing left to clear.
    expect(clear).toBeUndefined()
  })
})
