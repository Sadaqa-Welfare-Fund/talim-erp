/**
 * A detail page has two different "nothing to show" states: the record is not
 * there for this user (404, or 403 — the page says "may not exist or you may
 * not have access"), and the read failed (5xx, network). Only the second is a
 * failure worth a retry; each detail store's `fetchOne` says which it was.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, put: vi.fn(), post: vi.fn(), delete: vi.fn() }))

import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { useCampaignStore } from '~~/layers/campaigns/stores/useCampaignStore'
import { useContactStore } from '~~/layers/contacts/stores/useContactStore'
import { useProjectStore } from '~~/layers/projects/stores/useProjectStore'
import { useTaskStore } from '~~/layers/tasks/stores/useTaskStore'

const httpError = (statusCode: number) => Object.assign(new Error(`HTTP ${statusCode}`), { statusCode })

const stores = {
  partner: usePartnerStore,
  campaign: useCampaignStore,
  contact: useContactStore,
  project: useProjectStore,
  task: useTaskStore,
} as const

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
})

describe.each(Object.entries(stores))('%s store fetchOne', (_, use) => {
  it.each([404, 403])('marks a %i as not found', async (status) => {
    getMock.mockRejectedValue(httpError(status))
    const store = use()
    await store.fetchOne('x')
    expect(store.current).toBeNull()
    expect(store.notFound).toBe(true)
  })

  it('marks a server failure as a failed read, not a missing record', async () => {
    getMock.mockRejectedValue(httpError(500))
    const store = use()
    await store.fetchOne('x')
    expect(store.current).toBeNull()
    expect(store.notFound).toBe(false)
    expect(store.error).toBeTruthy()
  })

  it('clears the flag on the next read', async () => {
    getMock.mockRejectedValueOnce(httpError(404)).mockResolvedValueOnce({ id: 'x' })
    const store = use()
    await store.fetchOne('x')
    await store.fetchOne('x')
    expect(store.notFound).toBe(false)
  })
})
