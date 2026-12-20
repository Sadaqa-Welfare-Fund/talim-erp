import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { isQuickSearchable, useQuickSearchStore } from '../stores/useQuickSearchStore'
import { SEARCH_ROUTES } from '../constants/search-routes'
import type { QuickSearchResponse } from '../types/search'

function response(total = 1): QuickSearchResponse {
  return { groups: [{ entityType: 'Partners', count: total, items: [] }], total }
}

/** A promise the test resolves by hand, to order two responses. */
function deferred<T>() {
  let resolve!: (v: T) => void
  const promise = new Promise<T>((r) => { resolve = r })
  return { promise, resolve }
}

beforeEach(() => {
  setActivePinia(createPinia())
  vi.useFakeTimers()
  getMock.mockReset()
  getMock.mockResolvedValue(response())
})

afterEach(() => {
  vi.useRealTimers()
})

describe('isQuickSearchable', () => {
  it.each([
    ['', false], ['a', false], ['a b c', false], ['--', false], ['a-b', false],
    ['ab', true], ['a KE', true], ['  wa  ', true], ['é1', true],
  ])('%j → %s (the backend rule: a run of ≥ 2 letters/digits)', (q, ok) => {
    expect(isQuickSearchable(q)).toBe(ok)
  })

  it('refuses more than 200 characters, trimmed', () => {
    expect(isQuickSearchable('a'.repeat(200))).toBe(true)
    expect(isQuickSearchable(` ${'a'.repeat(200)} `)).toBe(true)
    expect(isQuickSearchable('a'.repeat(201))).toBe(false)
  })

  it('refuses more than 8 words, not counting punctuation-only ones', () => {
    expect(isQuickSearchable('one two three four five six seven eight')).toBe(true)
    expect(isQuickSearchable('one two three four five six seven eight nine')).toBe(false)
    expect(isQuickSearchable('one two three four five six seven eight - --')).toBe(true)
  })
})

describe('useQuickSearchStore', () => {
  it('waits 200 ms after the last keystroke before asking', async () => {
    const store = useQuickSearchStore()
    store.setQuery('wa')
    await vi.advanceTimersByTimeAsync(150)
    store.setQuery('wat')
    await vi.advanceTimersByTimeAsync(150)
    expect(getMock).not.toHaveBeenCalled()

    await vi.advanceTimersByTimeAsync(50)
    expect(getMock).toHaveBeenCalledTimes(1)
    expect(getMock).toHaveBeenCalledWith(
      SEARCH_ROUTES.quick,
      { q: 'wat', perType: 5 },
      { forbidden: 'soft', toast: false },
    )
  })

  it('sends the trimmed query', async () => {
    const store = useQuickSearchStore()
    store.setQuery('  water  ')
    await vi.advanceTimersByTimeAsync(200)
    expect(getMock.mock.calls[0]![1]).toEqual({ q: 'water', perType: 5 })
  })

  it('never calls without a run of two letters or digits, and clears the last result', async () => {
    const store = useQuickSearchStore()
    store.setQuery('water')
    await vi.advanceTimersByTimeAsync(200)
    expect(store.result).not.toBeNull()

    store.setQuery('a b')
    await vi.advanceTimersByTimeAsync(500)
    expect(getMock).toHaveBeenCalledTimes(1)
    expect(store.result).toBeNull()
    expect(store.searchable).toBe(false)
  })

  it('cancels a pending call when the query drops below the minimum', async () => {
    const store = useQuickSearchStore()
    store.setQuery('wa')
    await vi.advanceTimersByTimeAsync(100)
    store.setQuery('w')
    await vi.advanceTimersByTimeAsync(500)
    expect(getMock).not.toHaveBeenCalled()
  })

  it('sends the type limiter, and omits it when nothing is selected', async () => {
    const store = useQuickSearchStore()
    store.setQuery('water')
    store.setTypes(['Projects', 'Partners'])
    await vi.advanceTimersByTimeAsync(200)
    expect(getMock.mock.calls.map(c => c[1])).toContainEqual({ q: 'water', perType: 5, types: 'Projects,Partners' })

    getMock.mockClear()
    store.setTypes([])
    await vi.advanceTimersByTimeAsync(200)
    expect(getMock).toHaveBeenCalledTimes(1)
    expect(getMock.mock.calls[0]![1]).toEqual({ q: 'water', perType: 5 })
  })

  it('ignores a response that arrives after a newer one was asked for', async () => {
    const first = deferred<QuickSearchResponse>()
    const second = deferred<QuickSearchResponse>()
    getMock.mockReturnValueOnce(first.promise).mockReturnValueOnce(second.promise)

    const store = useQuickSearchStore()
    store.setQuery('wa')
    await vi.advanceTimersByTimeAsync(200)
    store.setQuery('water')
    await vi.advanceTimersByTimeAsync(200)

    second.resolve(response(9))
    await vi.advanceTimersByTimeAsync(0)
    first.resolve(response(1))
    await vi.advanceTimersByTimeAsync(0)

    expect(store.result?.total).toBe(9)
    expect(store.loading).toBe(false)
  })

  it('marks a failed read as failed, not as empty', async () => {
    getMock.mockRejectedValueOnce(new Error('boom'))
    const store = useQuickSearchStore()
    store.setQuery('water')
    await vi.advanceTimersByTimeAsync(200)
    expect(store.failed).toBe(true)
    expect(store.result).toBeNull()
    expect(store.loading).toBe(false)
  })

  it('reset clears the query, the limiter and any pending call', async () => {
    const store = useQuickSearchStore()
    store.setTypes(['Notes'])
    store.setQuery('water')
    store.reset()
    await vi.advanceTimersByTimeAsync(500)
    expect(getMock).not.toHaveBeenCalled()
    expect(store.q).toBe('')
    expect(store.types).toEqual([])
    expect(store.result).toBeNull()
  })

  it('drops a reply that lands after the palette was reset', async () => {
    const pending = deferred<QuickSearchResponse>()
    getMock.mockReturnValueOnce(pending.promise)
    const store = useQuickSearchStore()
    store.setQuery('water')
    await vi.advanceTimersByTimeAsync(200)
    store.reset()
    pending.resolve(response(9))
    await vi.advanceTimersByTimeAsync(0)
    expect(store.result).toBeNull()
    expect(store.loading).toBe(false)
  })

  it('records which query the result answers', async () => {
    const store = useQuickSearchStore()
    store.setQuery(' water ')
    await vi.advanceTimersByTimeAsync(200)
    expect(store.resultQ).toBe('water')
    store.setQuery('waters')
    expect(store.resultQ).toBe('water')
  })

  it('keeps the per-type counts of the last unlimited reply for the same query', async () => {
    getMock.mockImplementation((_: string, params: { types?: string }) => Promise.resolve(params.types
      ? { groups: [{ entityType: 'Projects', count: 3, items: [] }], total: 3 }
      : { groups: [{ entityType: 'Partners', count: 12, items: [] }, { entityType: 'Projects', count: 3, items: [] }], total: 15 }))
    const store = useQuickSearchStore()
    store.setQuery('water')
    await vi.advanceTimersByTimeAsync(200)
    store.setTypes(['Projects'])
    await vi.advanceTimersByTimeAsync(200)

    expect(getMock).toHaveBeenCalledTimes(2)
    expect(store.result?.total).toBe(3)
    expect(store.counts).toEqual({ Partners: 12, Projects: 3 })
    expect(store.allTotal).toBe(15)
  })

  it('asks for the unlimited counts too when the query changes under a limiter', async () => {
    const store = useQuickSearchStore()
    store.setTypes(['Projects'])
    store.setQuery('water')
    await vi.advanceTimersByTimeAsync(200)
    const params = getMock.mock.calls.map(c => c[1])
    expect(params).toEqual(expect.arrayContaining([
      { q: 'water', perType: 5, types: 'Projects' },
      { q: 'water', perType: 5 },
    ]))
    expect(getMock).toHaveBeenCalledTimes(2)
  })
})
