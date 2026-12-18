// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'

// Unmocked, the global auth middleware's `useAuth()` never settles in this
// sandbox and hangs the mount (see UserMenu.test.ts).
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

import RatioDial from '~~/layers/dashboard/components/RatioDial.vue'
import { semantic, surface, surfaceDark } from '~~/layers/shared/theme/tokens'

/** The arc's drawn share: 1 - dashoffset / dasharray length. */
function drawnShare(w: Awaited<ReturnType<typeof mountSuspended>>) {
  const arc = w.findAll('svg path')[1]!
  const length = Number(arc.attributes('stroke-dasharray')!.split(' ')[0])
  return 1 - Number(arc.attributes('stroke-dashoffset')) / length
}

describe('RatioDial', () => {
  it('shows the count, not the percentage, with its label', async () => {
    const w = await mountSuspended(RatioDial, { props: { value: 3, total: 12, label: 'approved' } })
    expect(w.text()).toContain('3')
    expect(w.text()).not.toContain('%')
    expect(w.text()).toContain('approved')
  })

  it('fills the arc to the share of the total', async () => {
    const w = await mountSuspended(RatioDial, { props: { value: 3, total: 12, label: 'approved' } })
    expect(drawnShare(w)).toBeCloseTo(0.25, 5)
  })

  it('draws an empty arc when the total is zero', async () => {
    const w = await mountSuspended(RatioDial, { props: { value: 0, total: 0, label: 'approved' } })
    expect(drawnShare(w)).toBeCloseTo(0, 5)
  })

  it('strokes its arc in the Ledger semantic colours and its track in the rule', async () => {
    const stroke = async (intent: 'good' | 'bad' | 'neutral') => {
      const w = await mountSuspended(RatioDial, { props: { value: 1, total: 2, label: 'x', intent } })
      const [track, arc] = w.findAll('svg path')
      return { track: track!.attributes('stroke'), arc: arc!.attributes('stroke') }
    }
    expect((await stroke('good')).arc).toBe(semantic.success)
    expect((await stroke('bad')).arc).toBe(semantic.danger)
    expect((await stroke('neutral')).arc).toBe(surface[500])
    expect([surface[200], surfaceDark[700]]).toContain((await stroke('good')).track)
  })
})
