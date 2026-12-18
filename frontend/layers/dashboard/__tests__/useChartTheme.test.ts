// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { ref } from 'vue'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { card, chartCategorical, surface, surfaceDark } from '~~/layers/shared/theme/tokens'
import { useChartTheme } from '~~/layers/dashboard/composables/useChartTheme'

const mode = ref<'light' | 'dark'>('light')
mockNuxtImport('useColorMode', () => () => mode)
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

describe('useChartTheme', () => {
  it('paints charts in the Ledger tokens, light', () => {
    mode.value = 'light'
    const t = useChartTheme()
    expect(t.surface.value).toBe(card.light)
    expect(t.categorical.value).toEqual([...chartCategorical.light])
    expect(t.muted.value).toBe(surface[300])
    const tip = t.baseOptions.value.plugins.tooltip
    expect(tip.backgroundColor).toBe(card.light)
    expect(tip.titleColor).toBe(surface[900])
    expect(tip.bodyColor).toBe(surface[600])
    expect(tip.borderColor).toBe(surface[200])
  })

  it('paints charts in the Ledger tokens, dark', () => {
    mode.value = 'dark'
    const t = useChartTheme()
    expect(t.surface.value).toBe(card.dark)
    expect(t.categorical.value).toEqual([...chartCategorical.dark])
    expect(t.muted.value).toBe(surfaceDark[600])
    const tip = t.baseOptions.value.plugins.tooltip
    expect(tip.backgroundColor).toBe(card.dark)
    expect(tip.titleColor).toBe(surfaceDark[100])
    expect(tip.bodyColor).toBe(surfaceDark[400])
    expect(tip.borderColor).toBe(surfaceDark[700])
  })
})
