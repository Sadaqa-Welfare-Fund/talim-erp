// @vitest-environment nuxt
/**
 * A stat card given `pressed` is a toggle: a real button carrying its state in
 * `aria-pressed`, so the strip can drive a filter. Without it the card stays a
 * plain cell — every existing caller passes nothing.
 */
import { describe, expect, it } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import AppStatCard from '~~/layers/shared/components/AppStatCard.vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const base = { label: 'Overdue', value: 4, icon: 'i-lucide-triangle-alert' }

describe('AppStatCard pressed', () => {
  it('stays a plain cell when pressed is not given', async () => {
    const w = await mountSuspended(AppStatCard, { props: base })

    expect(w.find('button').exists()).toBe(false)
  })

  it('renders a toggle button carrying its state', async () => {
    const off = await mountSuspended(AppStatCard, { props: { ...base, pressed: false } })
    expect(off.find('button').attributes('type')).toBe('button')
    expect(off.find('button').attributes('aria-pressed')).toBe('false')

    const on = await mountSuspended(AppStatCard, { props: { ...base, pressed: true } })
    expect(on.find('button').attributes('aria-pressed')).toBe('true')
  })

  it('reports a click to its caller', async () => {
    const w = await mountSuspended(AppStatCard, { props: { ...base, pressed: false } })

    await w.find('button').trigger('click')

    expect(w.emitted('click')).toHaveLength(1)
  })
})
