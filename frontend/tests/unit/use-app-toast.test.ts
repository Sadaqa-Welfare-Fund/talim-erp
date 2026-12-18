import { afterEach, describe, expect, it, vi } from 'vitest'
import { setAppToastHandle, useAppToast } from '~~/layers/shared/composables/useAppToast'

describe('useAppToast', () => {
  afterEach(() => setAppToastHandle(null))

  it('translates severity, summary, detail and life into a Nuxt UI toast', () => {
    const add = vi.fn()
    setAppToastHandle({ add })
    useAppToast().warn('Heads up', 'Something to know', 1234)
    expect(add).toHaveBeenCalledWith({
      title: 'Heads up',
      description: 'Something to know',
      color: 'warning',
      duration: 1234,
      icon: 'i-lucide-triangle-alert',
    })
  })

  it('applies the per-severity default duration and icon', () => {
    const add = vi.fn()
    setAppToastHandle({ add })
    const toast = useAppToast()
    toast.success('a')
    toast.error('b')
    expect(add.mock.calls.map(([t]) => [t.color, t.duration, t.icon])).toEqual([
      ['success', 3000, 'i-lucide-check'],
      ['error', 6000, 'i-lucide-circle-x'],
    ])
  })

  it('is a silent no-op before the plugin has registered a handle', () => {
    expect(() => useAppToast().info('nobody listening')).not.toThrow()
  })
})
