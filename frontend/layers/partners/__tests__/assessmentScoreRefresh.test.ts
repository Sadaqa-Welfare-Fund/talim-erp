import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: vi.fn(), put: vi.fn(), del: vi.fn() }))

import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'

function partner(assessmentScore: number | null) {
  return {
    id: 'p1',
    name: 'Crescent Relief Foundation',
    assessmentScore,
    status: { id: 'Active', name: 'Active', code: null },
  }
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
})

describe('usePartnerStore.refreshCurrent', () => {
  it('brings the recomputed projection back', async () => {
    getMock.mockResolvedValue(partner(3.42))
    const store = usePartnerStore()
    await store.fetchOne('p1')

    // A rating was recorded; the server recomputed the projection inside that
    // write's transaction, and no assessment response carries a partner.
    getMock.mockResolvedValue(partner(4.10))
    await store.refreshCurrent()

    expect(store.current?.assessmentScore).toBe(4.10)
  })

  it('never blanks the partner while it reads', async () => {
    getMock.mockResolvedValue(partner(3.42))
    const store = usePartnerStore()
    await store.fetchOne('p1')

    let release: (v: unknown) => void = () => {}
    getMock.mockReturnValue(new Promise((r) => { release = r }))

    const pending = store.refreshCurrent()

    // THE ASSERTION THIS SPLIT EXISTS FOR. `fetchOne` nulls `current` first —
    // right for a navigation, and here it would drop the detail page into its
    // empty state, unmounting the tab strip mid-action. The user would submit a
    // rating and watch the page they were reading vanish and return on Overview.
    expect(store.current).not.toBeNull()
    expect(store.current?.assessmentScore).toBe(3.42)

    release(partner(4.10))
    await pending
  })

  it('keeps the partner on screen when the read fails', async () => {
    getMock.mockResolvedValue(partner(3.42))
    const store = usePartnerStore()
    await store.fetchOne('p1')

    getMock.mockRejectedValue(new Error('boom'))
    await store.refreshCurrent()

    // There is a partner on screen and it was right a moment ago. Replacing it
    // with an error state because a background refresh failed takes away more
    // than the staleness costs.
    expect(store.current?.assessmentScore).toBe(3.42)
  })

  it('does nothing with no partner loaded', async () => {
    const store = usePartnerStore()

    await store.refreshCurrent()

    expect(getMock).not.toHaveBeenCalled()
  })
})
