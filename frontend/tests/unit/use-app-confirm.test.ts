import { beforeEach, describe, expect, it, vi } from 'vitest'
import {
  acceptConfirm,
  confirmStore,
  dismissConfirm,
  rejectConfirm,
  requireConfirm,
} from '~~/layers/shared/composables/useAppConfirm'

describe('useAppConfirm store', () => {
  beforeEach(() => {
    confirmStore.open = false
    confirmStore.options = null
    confirmStore.busy = false
  })

  it('require opens the dialog with the stored options', () => {
    requireConfirm({ header: 'Sure?', message: 'Really?' })
    expect(confirmStore.open).toBe(true)
    expect(confirmStore.options?.header).toBe('Sure?')
  })

  it('accept runs the callback, then closes', async () => {
    const accept = vi.fn()
    requireConfirm({ accept })
    await acceptConfirm()
    expect(accept).toHaveBeenCalledOnce()
    expect(confirmStore.open).toBe(false)
  })

  it('stays busy while an async accept runs', async () => {
    let resolve!: () => void
    requireConfirm({ accept: () => new Promise<void>((r) => { resolve = r }) })
    const pending = acceptConfirm()
    expect(confirmStore.busy).toBe(true)
    resolve()
    await pending
    expect(confirmStore.busy).toBe(false)
    expect(confirmStore.open).toBe(false)
  })

  it('reject runs the reject callback and closes', () => {
    const reject = vi.fn()
    requireConfirm({ reject })
    rejectConfirm()
    expect(reject).toHaveBeenCalledOnce()
    expect(confirmStore.open).toBe(false)
  })

  // PartnerForm's leave guard depends on this exact contract (see its comment):
  // onHide fires on EVERY close, and is the ONLY callback on a dismissal.
  it('fires onHide after accept, after reject, and alone on dismissal', async () => {
    const onHide = vi.fn()
    const accept = vi.fn()
    const reject = vi.fn()

    requireConfirm({ accept, onHide })
    await acceptConfirm()
    requireConfirm({ reject, onHide })
    rejectConfirm()
    requireConfirm({ accept, reject, onHide })
    dismissConfirm()

    expect(onHide).toHaveBeenCalledTimes(3)
    expect(accept).toHaveBeenCalledOnce()
    expect(reject).toHaveBeenCalledOnce()
  })
})
