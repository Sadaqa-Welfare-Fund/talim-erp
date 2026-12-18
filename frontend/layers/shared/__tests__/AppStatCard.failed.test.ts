// @vitest-environment nuxt
/**
 * A stat card whose statistics request failed must not print a figure: a 0
 * reads as a fact about the organisation, and nobody established it. The card
 * hatches the figure instead (LedgerMetric `unknown`).
 */
import { describe, expect, it } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import AppStatCard from '~~/layers/shared/components/AppStatCard.vue'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

describe('AppStatCard failed', () => {
  it('never prints 0 for a failed figure', async () => {
    const w = await mountSuspended(AppStatCard, {
      props: { label: 'Open tasks', value: 0, icon: 'i-lucide-list', failed: true },
    })
    expect(w.text()).not.toMatch(/\b0\b/)
    expect(w.find('.ledger-hatch[aria-label="Not available"]').exists()).toBe(true)
  })

  it('hatches rather than spinning a skeleton forever when the request failed', async () => {
    // The list pages hold `loading` while statistics are still null, and a
    // failed request leaves them null — failed has to win over loading.
    const w = await mountSuspended(AppStatCard, {
      props: { label: 'Open tasks', value: 0, icon: 'i-lucide-list', failed: true, loading: true },
    })
    expect(w.find('.ledger-hatch').exists()).toBe(true)
    expect(w.find('[data-slot="base"].animate-pulse, .animate-pulse').exists()).toBe(false)
  })

  it('prints the figure when not failed', async () => {
    const w = await mountSuspended(AppStatCard, {
      props: { label: 'Open tasks', value: 7, icon: 'i-lucide-list' },
    })
    expect(w.text()).toContain('7')
    expect(w.find('.ledger-hatch').exists()).toBe(false)
  })

  it('announces the hatched figure as a status', async () => {
    const w = await mountSuspended(AppStatCard, {
      props: { label: 'Open tasks', value: 0, icon: 'i-lucide-list', failed: true },
    })
    const hatch = w.find('.ledger-hatch')
    expect(hatch.attributes('role')).toBe('status')
    expect(hatch.text()).toBe('Not available')
  })
})
