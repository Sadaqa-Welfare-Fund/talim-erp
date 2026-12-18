// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import { nextTick } from 'vue'

// Unmocked, the global auth middleware's `useAuth()` never settles in this
// sandbox and hangs the mount (see UserMenu.test.ts).
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

/** happy-dom has no canvas, so chart.js itself is replaced by a recorder. */
const charts = vi.hoisted(() => [] as { canvas: unknown, config: Record<string, unknown>, destroy: ReturnType<typeof vi.fn> }[])
vi.mock('chart.js', () => {
  class Chart {
    static register = vi.fn()
    destroy = vi.fn()
    constructor(canvas: unknown, config: Record<string, unknown>) {
      charts.push({ canvas, config, destroy: this.destroy })
    }
  }
  return { Chart, registerables: [] }
})

import AppChart from '~~/layers/shared/components/AppChart.vue'

const data = { labels: ['A', 'B'], datasets: [{ data: [1, 2] }] }

beforeEach(() => {
  charts.length = 0
})

describe('AppChart', () => {
  it('draws the given type, data and options on its canvas', async () => {
    const w = await mountSuspended(AppChart, {
      props: { type: 'doughnut', data, options: { plugins: { legend: { display: false } } } },
    })

    expect(charts).toHaveLength(1)
    const [chart] = charts
    expect(chart!.canvas).toBe(w.find('canvas').element)
    expect(chart!.config.type).toBe('doughnut')
    expect(chart!.config.data).toEqual(data)
    expect(chart!.config.options).toMatchObject({ plugins: { legend: { display: false } } })
  })

  it('redraws when the data changes, destroying the old chart', async () => {
    const w = await mountSuspended(AppChart, { props: { type: 'doughnut', data } })
    const next = { labels: ['C'], datasets: [{ data: [3] }] }

    await w.setProps({ data: next })
    await nextTick()

    expect(charts).toHaveLength(2)
    expect(charts[0]!.destroy).toHaveBeenCalled()
    expect(charts[1]!.config.data).toEqual(next)
  })

  it('destroys the chart on unmount', async () => {
    const w = await mountSuspended(AppChart, { props: { type: 'doughnut', data } })
    w.unmount()
    expect(charts[0]!.destroy).toHaveBeenCalled()
  })
})
