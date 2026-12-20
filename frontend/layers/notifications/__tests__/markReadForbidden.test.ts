import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, put: vi.fn() }))

import { useNotificationsStore } from '~~/layers/notifications/stores/useNotificationsStore'

function inbox(unreadCount = 1) {
  return {
    page: {
      items: [{
        id: 'n1',
        subject: 'A task was assigned to you',
        body: 'You have been assigned the task "Task V6".',
        createdOnUtc: '2026-08-05T21:44:14Z',
        readAt: null,
        actionUrl: '/tasks/t1',
      }],
      page: 1,
      pageSize: 20,
      totalCount: 1,
      totalPages: 1,
    },
    unreadCount,
  }
}

function withStatus(status: number) {
  return Object.assign(new Error('nope'), { statusCode: status })
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  postMock.mockReset()
  getMock.mockResolvedValue(inbox())
})

describe('mark-read against a row that is not ours', () => {
  it('asks for the soft forbidden policy so a 403 cannot navigate', async () => {
    const store = useNotificationsStore()
    await store.fetchInbox()
    postMock.mockResolvedValue(undefined)

    await store.markRead('n1')

    // Without this, `useApi`'s default policy treats a 403 as a lost grant and
    // redirects to `/no-access` — throwing the reader out of their own inbox
    // over one stale row.
    expect(postMock.mock.calls[0]![2]).toEqual({ forbidden: 'soft' })
  })

  it('refetches on a 403, exactly as it does on a 404', async () => {
    const store = useNotificationsStore()
    await store.fetchInbox()
    postMock.mockRejectedValue(withStatus(403))

    const before = getMock.mock.calls.length
    const ok = await store.markRead('n1')

    // The API tells 403 and 404 apart so as not to confirm a stranger's mail
    // exists. From here they mean the same thing: the list is stale.
    //
    // Asserting WHICH read happened, not how many. The rollback rebuilds the
    // bell's list too, so a count would have to be edited every time that path
    // changes without the behaviour under test changing at all.
    const reads = getMock.mock.calls.slice(before).map((c) => c[1] as { unreadOnly?: boolean })
    expect(ok).toBe(false)
    expect(reads.some((r) => r.unreadOnly === false)).toBe(true)
    expect(store.unreadCount).toBe(1)
  })
})
