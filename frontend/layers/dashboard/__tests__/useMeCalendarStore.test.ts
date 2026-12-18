/**
 * The dashboard calendar's own store: one month at a time, paged with
 * prev/next/today, kept apart from `useMeOverviewStore` so paging never touches
 * the KPI tiles. `monthBounds` is real (not mocked) and TZ is pinned, so the
 * asserted `from`/`to` are exact instants.
 */
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useMeCalendarStore } from '~~/layers/dashboard/stores/useMeCalendarStore'
import type { MeCalendarItem } from '~~/layers/shared/types/me-calendar'

let savedTz: string | undefined
beforeAll(() => { savedTz = process.env.TZ; process.env.TZ = 'Europe/London' })
afterAll(() => {
  if (savedTz === undefined) delete process.env.TZ
  else process.env.TZ = savedTz
})

const item = (id: string, date = '2026-12-09T17:00:00Z'): MeCalendarItem => ({
  kind: 'task', id, title: id, date, dateKind: 'due', status: 'Pending',
  isOverdue: false, priority: 'Low', isBlocked: false, isPaused: null,
})
const reply = (...items: MeCalendarItem[]) => ({ from: 'x', to: 'y', items })

/** A promise the test resolves or rejects by hand, to order replies. */
function deferred<T>() {
  let resolve!: (v: T) => void
  let reject!: (e: unknown) => void
  const promise = new Promise<T>((res, rej) => { resolve = res; reject = rej })
  return { promise, resolve, reject }
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  getMock.mockResolvedValue(reply())
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 3, 10, 0)) // 3 Dec 2026, local
})
afterEach(() => { vi.useRealTimers() })

describe('useMeCalendarStore', () => {
  it('loads a month as Z-form instants with the soft, toast-less 403 policy', async () => {
    const store = useMeCalendarStore()
    getMock.mockResolvedValueOnce(reply(item('t1')))

    await store.load(new Date(2026, 11, 17))

    expect(getMock).toHaveBeenCalledWith(
      '/api/srm/me/calendar',
      { from: '2026-12-01T00:00:00.000Z', to: '2027-01-01T00:00:00.000Z' },
      { forbidden: 'soft', toast: false },
    )
    expect(store.month).toEqual(new Date(2026, 11, 1))
    expect(store.items.map((i) => i.id)).toEqual(['t1'])
    expect(store.loading).toBe(false)
    expect(store.error).toBeNull()
  })

  it('pages to the previous and next month', async () => {
    const store = useMeCalendarStore()
    await store.load(new Date(2026, 11, 1))

    await store.next()
    expect(store.month).toEqual(new Date(2027, 0, 1))
    await store.prev()
    await store.prev()
    expect(store.month).toEqual(new Date(2026, 10, 1))
    expect(getMock).toHaveBeenLastCalledWith(
      '/api/srm/me/calendar',
      { from: '2026-11-01T00:00:00.000Z', to: '2026-12-01T00:00:00.000Z' },
      expect.anything(),
    )
  })

  it('today() returns to the current month', async () => {
    const store = useMeCalendarStore()
    await store.load(new Date(2025, 4, 1))
    await store.today()
    expect(store.month).toEqual(new Date(2026, 11, 1))
  })

  it('clears the items as soon as the month changes, before the reply', async () => {
    const store = useMeCalendarStore()
    getMock.mockResolvedValueOnce(reply(item('dec')))
    await store.load(new Date(2026, 11, 1))

    const pending = deferred<ReturnType<typeof reply>>()
    getMock.mockReturnValueOnce(pending.promise)
    const loading = store.next()

    expect(store.items).toEqual([])
    expect(store.loading).toBe(true)
    pending.resolve(reply())
    await loading
  })

  it('reload() keeps the month and its items while re-requesting it', async () => {
    const store = useMeCalendarStore()
    getMock.mockResolvedValueOnce(reply(item('a')))
    await store.load(new Date(2026, 11, 1))

    const pending = deferred<ReturnType<typeof reply>>()
    getMock.mockReturnValueOnce(pending.promise)
    const loading = store.reload()
    expect(store.items.map((i) => i.id)).toEqual(['a'])

    pending.resolve(reply(item('a'), item('b')))
    await loading
    expect(store.month).toEqual(new Date(2026, 11, 1))
    expect(store.items.map((i) => i.id)).toEqual(['a', 'b'])
  })

  it('drops a stale reply for the SAME month (reload race)', async () => {
    const store = useMeCalendarStore()
    const first = deferred<ReturnType<typeof reply>>()
    const second = deferred<ReturnType<typeof reply>>()
    getMock.mockReturnValueOnce(first.promise).mockReturnValueOnce(second.promise)

    const a = store.load(new Date(2026, 11, 1))
    const b = store.reload()
    second.resolve(reply(item('new')))
    await b
    first.resolve(reply(item('old')))
    await a

    expect(store.items.map((i) => i.id)).toEqual(['new'])
  })

  it('a stale request does not clear the loading flag the newest one owns', async () => {
    const store = useMeCalendarStore()
    const first = deferred<ReturnType<typeof reply>>()
    const second = deferred<ReturnType<typeof reply>>()
    getMock.mockReturnValueOnce(first.promise).mockReturnValueOnce(second.promise)

    const a = store.load(new Date(2026, 11, 1))
    const b = store.next()
    first.resolve(reply(item('old')))
    await a

    expect(store.loading).toBe(true)
    expect(store.items).toEqual([])
    second.resolve(reply())
    await b
    expect(store.loading).toBe(false)
  })

  it('a stale failure does not set the error', async () => {
    const store = useMeCalendarStore()
    const first = deferred<ReturnType<typeof reply>>()
    getMock.mockReturnValueOnce(first.promise).mockResolvedValueOnce(reply(item('ok')))

    const a = store.load(new Date(2026, 11, 1))
    await store.next()
    first.reject(new Error('late boom'))
    await a

    expect(store.error).toBeNull()
    expect(store.items.map((i) => i.id)).toEqual(['ok'])
  })

  it('on failure keeps the items empty and sets the error', async () => {
    const store = useMeCalendarStore()
    getMock.mockRejectedValueOnce(new Error('boom'))
    await store.load(new Date(2026, 11, 1))

    expect(store.items).toEqual([])
    expect(store.error).toBe('boom')
    expect(store.loading).toBe(false)

    getMock.mockResolvedValueOnce(reply(item('back')))
    await store.reload()
    expect(store.error).toBeNull()
    expect(store.items.map((i) => i.id)).toEqual(['back'])
  })
})
