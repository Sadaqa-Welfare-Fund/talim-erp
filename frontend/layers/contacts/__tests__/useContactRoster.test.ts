import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useContactRoster } from '~~/layers/contacts/composables/useContactRoster'

const ROUTE = '/api/contacts'

function page(ids: string[], totalPages: number, pageNumber = 1) {
  return {
    items: ids.map((id) => ({ id })),
    page: pageNumber,
    pageSize: 100,
    totalCount: totalPages * 100,
    totalPages,
  }
}

function calls() {
  return getMock.mock.calls.filter((c) => c[0] === ROUTE)
}

function paramsOf(i: number): Record<string, unknown> {
  return calls()[i]![1] as Record<string, unknown>
}

/**
 * Reading a partner's whole roster as identifiers.
 *
 * The two properties here are the ones whose absence is invisible: stopping at
 * the first page, and filtering to active contacts. Either would produce a
 * shorter notes feed that looks exactly like a partner who has fewer notes.
 */
describe('useContactRoster', () => {
  beforeEach(() => {
    getMock.mockReset()
  })

  it('returns the ids from a single page', async () => {
    getMock.mockResolvedValue(page(['c1', 'c2', 'c3'], 1))

    const ids = await useContactRoster().listContactIdsForPartner('p1')

    expect(ids).toEqual(['c1', 'c2', 'c3'])
    expect(calls()).toHaveLength(1)
  })

  it('asks for the partner and the largest permitted page', async () => {
    getMock.mockResolvedValue(page(['c1'], 1))

    await useContactRoster().listContactIdsForPartner('p1')

    expect(paramsOf(0).partnerId).toBe('p1')
    expect(paramsOf(0).pageSize).toBe(100)
    expect(paramsOf(0).pageNumber).toBe(1)
  })

  /**
   * The `notes` capability holds that notes are never gated on the owner's
   * state. Sending `isActive` at all would put a decision on the wire this read
   * does not make; sending `true` would hide the departed contact whose notes
   * most often explain why they left.
   */
  it('does not restrict by active state', async () => {
    getMock.mockResolvedValue(page(['c1'], 1))

    await useContactRoster().listContactIdsForPartner('p1')

    expect(paramsOf(0)).not.toHaveProperty('isActive')
  })

  /**
   * Stopping after one page is the silent failure this loop exists to prevent:
   * the caller would build a shorter filter and get a shorter feed, both of
   * which look like the data.
   */
  it('pages until the roster is exhausted', async () => {
    getMock
      .mockResolvedValueOnce(page(['c1', 'c2'], 3, 1))
      .mockResolvedValueOnce(page(['c3', 'c4'], 3, 2))
      .mockResolvedValueOnce(page(['c5'], 3, 3))

    const ids = await useContactRoster().listContactIdsForPartner('p1')

    expect(ids).toEqual(['c1', 'c2', 'c3', 'c4', 'c5'])
    expect(calls()).toHaveLength(3)
    expect(paramsOf(1).pageNumber).toBe(2)
    expect(paramsOf(2).pageNumber).toBe(3)
  })

  it('stops rather than looping when the roster is empty', async () => {
    getMock.mockResolvedValue(page([], 0))

    const ids = await useContactRoster().listContactIdsForPartner('p1')

    expect(ids).toEqual([])
    expect(calls()).toHaveLength(1)
  })

  /** No shared state: two reads for different partners cannot see each other. */
  it('holds nothing between calls', async () => {
    getMock.mockResolvedValueOnce(page(['c1'], 1)).mockResolvedValueOnce(page(['c9'], 1))

    const roster = useContactRoster()
    const first = await roster.listContactIdsForPartner('p1')
    const second = await roster.listContactIdsForPartner('p2')

    expect(first).toEqual(['c1'])
    expect(second).toEqual(['c9'])
  })

  it('propagates a failure rather than returning a short roster', async () => {
    getMock.mockRejectedValue(new Error('boom'))

    await expect(useContactRoster().listContactIdsForPartner('p1')).rejects.toThrow('boom')
  })
})
