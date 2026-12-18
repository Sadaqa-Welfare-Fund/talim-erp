import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useMeOverviewStore } from '~~/layers/dashboard/stores/useMeOverviewStore'

const sample = {
  generatedAt: '2026-08-14T05:47:07Z',
  tasks: { open: 4, overdue: 1, blocked: 0, dueSoonCount: 1, dueSoon: [{ id: 't1', title: 'Fix contacts', dueAt: '2026-08-15T05:16:00Z', priority: 'Low', status: 'Pending' }] },
  projects: { total: 2, active: 2, delayed: 1, dueSoonCount: 1, dueSoon: [{ id: 'p1', title: 'project 1', endDate: '2026-08-15T14:00:00Z', status: 'Draft' }] },
  campaigns: { total: 2, active: 2, delayed: 0, dueSoonCount: 1, dueSoon: [{ id: 'c1', name: 'Qurban 2027', endDate: '2026-08-14T14:00:00Z', status: 'Active' }] },
}

describe('useMeOverviewStore', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    getMock.mockReset()
    getMock.mockResolvedValue(sample)
  })

  it('fetches /me/overview with the soft-forbidden policy and stores the result', async () => {
    const store = useMeOverviewStore()
    await store.fetch()
    expect(getMock).toHaveBeenCalledWith('/api/srm/me/overview', undefined, { forbidden: 'soft' })
    expect(store.overview?.tasks.open).toBe(4)
    expect(store.loading).toBe(false)
    expect(store.error).toBeNull()
  })

  it('captures the error message and clears loading on failure', async () => {
    getMock.mockRejectedValueOnce(new Error('boom'))
    const store = useMeOverviewStore()
    await store.fetch()
    expect(store.error).toBe('boom')
    expect(store.loading).toBe(false)
  })
})
