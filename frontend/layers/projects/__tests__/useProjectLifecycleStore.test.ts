/**
 * The lifecycle behind the project detail stepper — its own store, apart from the shared activity store, so
 * opening the audit trail never repages the stepper and the stepper never repages the trail.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useProjectLifecycleStore } from '~~/layers/projects/stores/useProjectLifecycleStore'

const LIFECYCLE = { entries: [{ status: 'Created', occurredOnUtc: '2026-02-01T09:00:00Z', actor: null }], rejectionReason: null, cancellationReason: null }

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
})

describe('useProjectLifecycleStore', () => {
  it('reads the lifecycle of the project it is given', async () => {
    getMock.mockResolvedValue(LIFECYCLE)
    const store = useProjectLifecycleStore()
    await store.fetch('pr1')
    expect(getMock).toHaveBeenCalledWith('/api/projects/pr1/lifecycle')
    expect(store.lifecycle).toEqual(LIFECYCLE)
  })

  it('holds nothing after a failed read, so the stepper shows undated steps', async () => {
    getMock.mockResolvedValueOnce(LIFECYCLE).mockRejectedValueOnce(new Error('boom'))
    const store = useProjectLifecycleStore()
    await store.fetch('pr1')
    await store.fetch('pr1')
    expect(store.lifecycle).toBeNull()
  })

  it('drops the previous project\'s lifecycle as soon as another project is asked for', async () => {
    getMock.mockResolvedValueOnce(LIFECYCLE).mockImplementationOnce(() => new Promise(() => {}))
    const store = useProjectLifecycleStore()
    await store.fetch('a')
    void store.fetch('b')
    expect(store.lifecycle).toBeNull()
  })

  it('keeps the held lifecycle while the same project is read again', async () => {
    getMock.mockResolvedValueOnce(LIFECYCLE).mockImplementationOnce(() => new Promise(() => {}))
    const store = useProjectLifecycleStore()
    await store.fetch('a')
    void store.fetch('a')
    expect(store.lifecycle).toEqual(LIFECYCLE)
  })

  it('keeps the newest project when an older read settles last', async () => {
    let settleOld!: (v: unknown) => void
    getMock
      .mockImplementationOnce(() => new Promise((r) => { settleOld = r }))
      .mockResolvedValueOnce({ ...LIFECYCLE, cancellationReason: 'B' })
    const store = useProjectLifecycleStore()
    const old = store.fetch('a')
    await store.fetch('b')
    settleOld({ ...LIFECYCLE, cancellationReason: 'A' })
    await old
    expect(store.lifecycle?.cancellationReason).toBe('B')
  })
})
