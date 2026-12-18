// @vitest-environment nuxt
/**
 * The stat card prints its icon again, beside the label, in the entity colour
 * the page passes as `accent` (talim keeps the entity palette for icons). A
 * Ledger metric has no icon tile: the icon takes the accent's INK only, never
 * its tinted background.
 */
import { describe, expect, it } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import AppStatCard from '~~/layers/shared/components/AppStatCard.vue'
import { entity } from '~~/layers/shared/theme/tokens'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

describe('AppStatCard icon', () => {
  it('prints the icon in the accent\'s ink, without its tint', async () => {
    const w = await mountSuspended(AppStatCard, {
      props: { label: 'All tasks', value: 12, icon: 'i-lucide-square-check', accent: entity.task },
    })
    const icon = w.find('[name="i-lucide-square-check"]')
    expect(icon.exists()).toBe(true)
    expect(icon.classes()).toEqual(expect.arrayContaining(['text-violet-700', 'dark:text-violet-300']))
    expect(icon.classes().some(c => /(^|:)bg-/.test(c))).toBe(false)
    expect(icon.attributes('aria-hidden')).toBe('true')
  })

  it('prints the icon in the label\'s muted ink when there is no accent', async () => {
    const w = await mountSuspended(AppStatCard, {
      props: { label: 'Overdue', value: 3, icon: 'i-lucide-clock' },
    })
    const icon = w.find('[name="i-lucide-clock"]')
    expect(icon.exists()).toBe(true)
    expect(icon.classes()).toContain('text-surface-500')
  })

  it('prints the icon in the tone\'s status colour when a tone is given', async () => {
    const w = await mountSuspended(AppStatCard, {
      props: { label: 'Overdue', value: 3, icon: 'i-lucide-clock', tone: 'danger' },
    })
    expect(w.find('[name="i-lucide-clock"]').classes()).toContain('ledger-ink-alert')
  })
})
