// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import LedgerPageHead from '~~/layers/shared/components/ledger/LedgerPageHead.vue'
import LedgerMetric from '~~/layers/shared/components/ledger/LedgerMetric.vue'
import LedgerStatement from '~~/layers/shared/components/ledger/LedgerStatement.vue'
import LedgerTally from '~~/layers/shared/components/ledger/LedgerTally.vue'
import LedgerBreakdown from '~~/layers/shared/components/ledger/LedgerBreakdown.vue'

// See UserMenu.test.ts: unmocked, the global auth middleware never settles here.
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

/** Smoke tests: each copied Ledger component mounts in talim and prints its data. */
describe('Ledger components', () => {
  it('LedgerPageHead prints its title and subtitle', async () => {
    const w = await mountSuspended(LedgerPageHead, { props: { title: 'Partners', subtitle: '12 partners' } })
    expect(w.text()).toContain('Partners')
    expect(w.text()).toContain('12 partners')
  })

  it('LedgerMetric prints its label and value', async () => {
    const w = await mountSuspended(LedgerMetric, { props: { label: 'Open tasks', value: 7 } })
    expect(w.text()).toContain('Open tasks')
    expect(w.text()).toContain('7')
  })

  it('LedgerMetric splits a ratio on the slash', async () => {
    const w = await mountSuspended(LedgerMetric, { props: { label: 'Done / total', value: '3 / 9' } })
    expect(w.text()).toMatch(/3\s*\/\s*9/)
  })

  it('LedgerStatement prints its label and body', async () => {
    const w = await mountSuspended(LedgerStatement, { props: { label: 'Nothing due', body: 'All clear today.' } })
    expect(w.text()).toContain('Nothing due')
    expect(w.text()).toContain('All clear today.')
  })

  it('LedgerTally prints its label and value', async () => {
    const w = await mountSuspended(LedgerTally, { props: { label: 'Contacts', value: 42 } })
    expect(w.text()).toContain('Contacts')
    expect(w.text()).toContain('42')
  })

  it('LedgerBreakdown prints its title and segments', async () => {
    const w = await mountSuspended(LedgerBreakdown, {
      props: { title: 'By country', segments: [{ key: 'tr', label: 'Turkey', count: 5 }] },
    })
    expect(w.text()).toContain('By country')
    expect(w.text()).toContain('Turkey')
    expect(w.text()).toContain('5')
  })
})
