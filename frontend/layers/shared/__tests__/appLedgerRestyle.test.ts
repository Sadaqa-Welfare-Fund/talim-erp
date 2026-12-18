// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import AppStatCard from '~~/layers/shared/components/AppStatCard.vue'
import AppStatusChip from '~~/layers/shared/components/AppStatusChip.vue'
import AppPageHeader from '~~/layers/shared/components/AppPageHeader.vue'

// See UserMenu.test.ts: unmocked, the global auth middleware never settles here.
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

describe('App* on Ledger', () => {
  it('AppStatCard renders through LedgerMetric', async () => {
    const w = await mountSuspended(AppStatCard, { props: { label: 'Open tasks', value: 3, icon: 'i-lucide-list' } })
    expect(w.findComponent({ name: 'LedgerMetric' }).exists()).toBe(true)
    expect(w.text()).toContain('Open tasks')
    expect(w.text()).toContain('3')
  })

  it('AppStatCard raises a danger count to the alert ink', async () => {
    const w = await mountSuspended(AppStatCard, { props: { label: 'Overdue', value: 2, icon: 'i-lucide-clock', tone: 'danger' } })
    expect(w.findComponent({ name: 'LedgerMetric' }).props('tone')).toBe('alert')
  })

  it('AppPageHeader renders through LedgerPageHead', async () => {
    const w = await mountSuspended(AppPageHeader, { props: { title: 'Partners', subtitle: 'All partners', description: 'Who we work with.' } })
    expect(w.findComponent({ name: 'LedgerPageHead' }).exists()).toBe(true)
    expect(w.text()).toContain('Partners')
    expect(w.text()).toContain('All partners')
    expect(w.text()).toContain('Who we work with.')
  })

  it('AppStatusChip is a soft UBadge, as talim prints status in its tables', async () => {
    const w = await mountSuspended(AppStatusChip, { props: { label: 'Draft', tone: 'neutral' } })
    const badge = w.findComponent({ name: 'UBadge' })
    expect(badge.exists()).toBe(true)
    expect(badge.props('variant')).toBe('soft')
    expect(w.text()).toContain('Draft')
    expect(w.find('.ledger-mark').exists()).toBe(false)
  })

  it.each([
    ['primary', 'primary'], ['success', 'success'], ['warn', 'warning'],
    ['danger', 'error'], ['info', 'info'], ['neutral', 'neutral'],
  ] as const)('AppStatusChip maps tone %s to badge colour %s', async (tone, color) => {
    const w = await mountSuspended(AppStatusChip, { props: { label: 'X', tone } })
    expect(w.findComponent({ name: 'UBadge' }).props('color')).toBe(color)
  })

  it('AppStatusChip paints a categorical accent with the entity tint', async () => {
    const w = await mountSuspended(AppStatusChip, { props: { label: 'Donor', accent: 'bg-teal-50 text-teal-700 dark:bg-teal-950/40 dark:text-teal-300' } })
    const cls = w.findComponent({ name: 'UBadge' }).classes()
    expect(cls).toEqual(expect.arrayContaining(['bg-teal-50', 'text-teal-700']))
  })

  it('AppStatusChip shows the judgement icon when given one', async () => {
    const w = await mountSuspended(AppStatusChip, { props: { label: '3 overdue', tone: 'danger', icon: 'i-lucide-clock-alert' } })
    expect(w.findComponent({ name: 'UBadge' }).props('icon')).toBe('i-lucide-clock-alert')
  })
})
