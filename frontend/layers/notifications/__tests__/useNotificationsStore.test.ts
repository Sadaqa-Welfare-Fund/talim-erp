import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
/**
 * ALL THREE VERBS ARE MOCKED, and only the right one may be used. A mock
 * exposing just the verb the implementation already chose cannot test the verb
 * — it agrees with whatever it finds. Mark-read is `POST`; the previous
 * implementation of this feature sent `PUT` at the same URL and every call
 * failed.
 */
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, put: putMock }))

import { useNotificationsStore } from '~~/layers/notifications/stores/useNotificationsStore'

function item(overrides: Record<string, unknown> = {}) {
  return {
    id: 'n1',
    subject: 'A task was assigned to you',
    body: 'You have been assigned the task "Task V6".',
    createdOnUtc: '2026-08-05T21:44:14.036286+00:00',
    readAt: null,
    actionUrl: '/tasks/ffb4d2fd-8613-4c37-a4b1-ded3d134d04c',
    ...overrides,
  }
}

/**
 * The envelope as the API returns it — page fields NESTED, `unreadCount` beside
 * them. Every other paged read in this app is flat.
 *
 * `totalCount` defaults to `items.length` but can be overridden: it is what
 * `dropdownTotal` is read from, and several tests need it to disagree with
 * "how many rows came back on this page" on purpose — an all-read dropdown
 * page still has a nonzero ever-received total, for one.
 */
function inbox(items: Record<string, unknown>[], unreadCount: number, opts: { page?: number, totalCount?: number } = {}) {
  const { page = 1, totalCount = items.length } = opts
  return {
    page: { items, page, pageSize: 20, totalCount, totalPages: 1 },
    unreadCount,
  }
}

function notFound() {
  return Object.assign(new Error('Not Found'), { statusCode: 404 })
}

/**
 * The reads issued after a given point, by their query.
 *
 * Asserting WHICH reads happened rather than HOW MANY: the count changed the
 * moment the two lists were split, while the intent — "both are re-read from
 * the server" — did not. A count assertion would have had to be edited for a
 * refactor that did not change the behaviour it was guarding.
 *
 * Distinguished by `pageSize`, not `unreadOnly`: both the dropdown and the
 * inbox now ask `unreadOnly: false`, so `pageSize` — 5 for the bell, 20 for
 * the inbox page — is the only thing in the query that still tells the two
 * apart.
 */
function readsSince(before: number): { pageSize?: number }[] {
  return getMock.mock.calls.slice(before).map((c) => c[1] as { pageSize?: number })
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  postMock.mockReset()
  putMock.mockReset()
  postMock.mockResolvedValue(undefined)
})

describe('useNotificationsStore.fetchInbox', () => {
  it('takes the unread count from the server, not from the items', async () => {
    // ONE item, FORTY unread. The fixture disagrees on purpose: where the two
    // numbers match, this test cannot fail, and counting the page is exactly
    // the defect it exists to catch.
    getMock.mockResolvedValue(inbox([item()], 40))
    const store = useNotificationsStore()

    await store.fetchInbox()

    expect(store.items).toHaveLength(1)
    expect(store.unreadCount).toBe(40)
  })

  it('reads the nested envelope', async () => {
    getMock.mockResolvedValue({
      page: { items: [item()], page: 3, pageSize: 20, totalCount: 57, totalPages: 3 },
      unreadCount: 4,
    })
    const store = useNotificationsStore()

    await store.fetchInbox(3)

    expect(store.pageNumber).toBe(3)
    expect(store.totalCount).toBe(57)
    expect(store.totalPages).toBe(3)
  })
})

describe('useNotificationsStore.fetchDropdown', () => {
  it('asks for the latest five, read and unread alike', async () => {
    getMock.mockResolvedValue(inbox([], 0))
    const store = useNotificationsStore()

    await store.fetchDropdown()

    expect(getMock.mock.calls[0]![1]).toMatchObject({ unreadOnly: false, pageSize: 5 })
  })

  it('tracks the ever-received total separately from the page it read', async () => {
    // FIVE rows on the page, FIFTY-SEVEN ever received: the fixture disagrees
    // on purpose, the same way `fetchInbox`'s test disagrees `unreadCount` from
    // the page length above — reading `items.length` here is exactly the
    // defect this field exists to catch.
    getMock.mockResolvedValue(inbox([item(), item({ id: 'n2' })], 2, { totalCount: 57 }))
    const store = useNotificationsStore()

    await store.fetchDropdown()

    expect(store.dropdownItems).toHaveLength(2)
    expect(store.dropdownTotal).toBe(57)
  })
})

describe('the two lists are separate', () => {
  it('a poll does not replace the page a reader is on', async () => {
    const store = useNotificationsStore()

    // The inbox page: twenty rows, read and unread, sitting on page 3.
    getMock.mockResolvedValue({
      page: {
        items: [item(), item({ id: 'n2', readAt: '2026-08-05T22:00:00Z' })],
        page: 3,
        pageSize: 20,
        totalCount: 57,
        totalPages: 3,
      },
      unreadCount: 40,
    })
    await store.fetchInbox(3)

    // Sixty seconds later the bell polls, and the server answers its own
    // narrower question: its latest five, one page.
    getMock.mockResolvedValue({
      page: { items: [item({ id: 'u1' })], page: 1, pageSize: 5, totalCount: 40, totalPages: 8 },
      unreadCount: 40,
    })
    await store.fetchDropdown()

    // While the two shared one array, this is where the reader's twenty rows
    // became five and the paginator jumped to the dropdown's totals — by doing
    // nothing but leaving the page open.
    expect(store.items).toHaveLength(2)
    expect(store.pageNumber).toBe(3)
    expect(store.totalCount).toBe(57)
    expect(store.totalPages).toBe(3)
    expect(store.dropdownItems).toHaveLength(1)
    expect(store.dropdownItems[0]!.id).toBe('u1')
  })

  it('an inbox read does not empty the bell', async () => {
    const store = useNotificationsStore()

    getMock.mockResolvedValue(inbox([item({ id: 'u1' })], 3))
    await store.fetchDropdown()

    // The reader opens the inbox on a page holding nothing unread.
    getMock.mockResolvedValue(inbox([item({ id: 'n9', readAt: '2026-08-05T22:00:00Z' })], 3))
    await store.fetchInbox(2)

    expect(store.dropdownItems).toHaveLength(1)
    expect(store.unreadCount).toBe(3)
  })

  it('marking read moves both copies of the same row', async () => {
    const store = useNotificationsStore()

    getMock.mockResolvedValue(inbox([item()], 4))
    await store.fetchDropdown()
    getMock.mockResolvedValue(inbox([item()], 4))
    await store.fetchInbox()

    await store.markRead('n1')

    // The page shows it read; the bell ALSO shows it read, in place — the
    // dropdown mixes read and unread now, so a row just read still belongs.
    expect(store.items[0]!.readAt).not.toBeNull()
    expect(store.dropdownItems.find((n) => n.id === 'n1')?.readAt).not.toBeNull()
    expect(store.unreadCount).toBe(3)
  })
})

describe('useNotificationsStore.markRead', () => {
  it('POSTs, and does not PUT', async () => {
    getMock.mockResolvedValue(inbox([item()], 1))
    const store = useNotificationsStore()
    await store.fetchInbox()

    await store.markRead('n1')

    expect(postMock).toHaveBeenCalledTimes(1)
    expect(postMock.mock.calls[0]![0]).toBe('/api/notifications/n1/read')
    expect(putMock).not.toHaveBeenCalled()
  })

  it('marks the row and decrements before the request resolves', async () => {
    getMock.mockResolvedValue(inbox([item()], 4))
    const store = useNotificationsStore()
    await store.fetchInbox()

    let release: () => void = () => {}
    postMock.mockReturnValue(new Promise<void>((r) => { release = () => r() }))

    const pending = store.markRead('n1')

    // The click has to land before the network answers, or a list row reads as
    // a click that did not register.
    expect(store.items[0]!.readAt).not.toBeNull()
    expect(store.unreadCount).toBe(3)

    release()
    await pending
  })

  it('restores the row AND the count when the request fails', async () => {
    getMock.mockResolvedValue(inbox([item()], 4))
    const store = useNotificationsStore()
    await store.fetchInbox()
    postMock.mockRejectedValue(new Error('boom'))

    const ok = await store.markRead('n1')

    // The assertion the whole optimistic decision rests on. Optimism without
    // rollback is worse than waiting: it states something false and never
    // corrects it.
    expect(ok).toBe(false)
    expect(store.items[0]!.readAt).toBeNull()
    expect(store.unreadCount).toBe(4)
  })

  it('leaves the row in place, restyled back to unread, when the refetch fails too', async () => {
    getMock.mockResolvedValue(inbox([item(), item({ id: 'n2' }), item({ id: 'n3' })], 4))
    const store = useNotificationsStore()
    await store.fetchDropdown()

    // The connection is down, which fails the write AND the read that used to
    // be the only thing restoring this list. `fetchDropdown` swallows its error
    // by design, so nothing here is going to report it either.
    postMock.mockRejectedValue(new Error('offline'))
    getMock.mockRejectedValue(new Error('offline'))

    const ok = await store.markRead('n2')

    // Before the snapshot, this left the badge saying four above a list of two.
    expect(ok).toBe(false)
    expect(store.unreadCount).toBe(4)
    // The dropdown never removed the row to begin with — read and unread sit
    // side by side now — so there is no index to restore, only `readAt` to
    // revert, in place, at the MIDDLE position it always occupied.
    expect(store.dropdownItems.map((n) => n.id)).toEqual(['n1', 'n2', 'n3'])
    expect(store.dropdownItems[1]!.readAt).toBeNull()
  })

  it('refetches on a 404 instead of reporting an error', async () => {
    getMock.mockResolvedValue(inbox([item()], 4))
    const store = useNotificationsStore()
    await store.fetchInbox()
    postMock.mockRejectedValue(notFound())

    const before = getMock.mock.calls.length
    await store.markRead('n1')

    // A 404 means "not yours OR does not exist" — the API declines to say
    // which. Either way this client is holding a row the server will not act
    // on, so BOTH lists are stale: the bell's five-row read AND the inbox's
    // twenty-row read, told apart here by `pageSize` since both now ask
    // `unreadOnly: false`.
    const reads = readsSince(before)
    expect(reads.some((r) => r.pageSize === 5)).toBe(true)
    expect(reads.some((r) => r.pageSize === 20)).toBe(true)
    expect(store.error).toBeNull()
  })

  it('does not read the inbox on a 404 when the inbox was never opened', async () => {
    // The bell alone, on some other page. `items` is empty because no inbox
    // page ever mounted, not because the inbox is empty.
    getMock.mockResolvedValue(inbox([item()], 4))
    const store = useNotificationsStore()
    await store.fetchDropdown()
    postMock.mockRejectedValue(notFound())

    const before = getMock.mock.calls.length
    await store.markRead('n1')

    // A twenty-row read spent on a list nobody is looking at, and on failure an
    // `error` planted in a store no page on screen is rendering.
    const reads = readsSince(before)
    expect(reads.some((r) => r.pageSize === 20)).toBe(false)
    expect(reads.some((r) => r.pageSize === 5)).toBe(true)
  })

  it('does not decrement twice for an already-read notification', async () => {
    getMock.mockResolvedValue(inbox([item({ readAt: '2026-08-05T22:00:00Z' })], 4))
    const store = useNotificationsStore()
    await store.fetchInbox()

    await store.markRead('n1')

    expect(store.unreadCount).toBe(4)
    expect(postMock).not.toHaveBeenCalled()
  })
})

describe('useNotificationsStore.markAllRead', () => {
  it('zeroes the count, then refetches so both come from the server', async () => {
    getMock.mockResolvedValue(inbox([item(), item({ id: 'n2' })], 2))
    const store = useNotificationsStore()
    await store.fetchInbox()

    const before = getMock.mock.calls.length
    await store.markAllRead()

    // Both from the server: the endpoint clears rows this client never loaded,
    // so neither list can be brought up to date from what it was holding.
    expect(postMock.mock.calls[0]![0]).toBe('/api/notifications/read-all')
    const reads = readsSince(before)
    expect(reads.some((r) => r.pageSize === 5)).toBe(true)
    expect(reads.some((r) => r.pageSize === 20)).toBe(true)
    expect(store.items.every((n) => n.readAt)).toBe(true)
  })

  it('marks the dropdown rows read in place, rather than emptying them', async () => {
    getMock.mockResolvedValue(inbox([item(), item({ id: 'n2' })], 2))
    const store = useNotificationsStore()
    await store.fetchDropdown()

    await store.markAllRead()

    // The dropdown shows read and unread alike now, so the endpoint clearing
    // everything unread must leave the rows on screen, restyled — never
    // emptied, which would be indistinguishable from "nothing was ever sent".
    expect(store.dropdownItems).toHaveLength(2)
    expect(store.dropdownItems.every((n) => n.readAt)).toBe(true)
  })

  it('restores everything when the request fails', async () => {
    getMock.mockResolvedValue(inbox([item(), item({ id: 'n2' })], 2))
    const store = useNotificationsStore()
    await store.fetchInbox()
    await store.fetchDropdown()
    postMock.mockRejectedValue(new Error('boom'))

    await store.markAllRead()

    expect(store.unreadCount).toBe(2)
    expect(store.items.every((n) => n.readAt === null)).toBe(true)
    expect(store.dropdownItems.every((n) => n.readAt === null)).toBe(true)
  })
})

describe('useNotificationsStore.setPreference', () => {
  it('PUTs one channel and rolls back on failure', async () => {
    getMock.mockResolvedValue([
      { channel: 'Email', isEnabled: true },
      { channel: 'InApp', isEnabled: true },
    ])
    const store = useNotificationsStore()
    await store.fetchPreferences()
    putMock.mockRejectedValue(new Error('boom'))

    await store.setPreference('Email', false)

    expect(putMock.mock.calls[0]![1]).toEqual({ channel: 'Email', isEnabled: false })
    expect(store.preferences.find((p) => p.channel === 'Email')!.isEnabled).toBe(true)
  })

  it('asks for the soft forbidden policy, so a revoked manage grant cannot evict the reader', async () => {
    getMock.mockResolvedValue([{ channel: 'Email', isEnabled: true }])
    const store = useNotificationsStore()
    await store.fetchPreferences()
    putMock.mockResolvedValue(undefined)

    await store.setPreference('Email', false)

    // Reading these settings needs `notifications.access` and writing them
    // needs `notifications:preferences.manage`, and the page renders that split
    // rather than hiding it. Under the default policy, a manage grant revoked
    // while the page is open would answer one toggle with `/no-access`, a page
    // the middleware would let this caller leave again at once.
    expect(putMock.mock.calls[0]![2]).toEqual({ forbidden: 'soft' })
  })
})
