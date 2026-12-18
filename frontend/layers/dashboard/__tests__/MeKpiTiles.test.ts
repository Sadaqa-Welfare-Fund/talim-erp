import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import { defineComponent, h } from 'vue'
import MeKpiTiles from '~~/layers/dashboard/components/MeKpiTiles.vue'

const AppStatCard = defineComponent({ props: { label: String, value: [Number, String], accent: String }, setup: p => () => h('div', { class: `stat ${p.accent}` }, `${p.label}:${p.value}`) })

const overview = {
  generatedAt: 'x',
  tasks: { open: 4, overdue: 1, blocked: 0, dueSoonCount: 1, dueSoon: [], overdueItems: [] },
  projects: { total: 2, active: 2, delayed: 1, dueSoonCount: 1, dueSoon: [] },
  campaigns: { total: 2, active: 2, delayed: 0, dueSoonCount: 1, dueSoon: [] },
}

describe('MeKpiTiles', () => {
  it('renders one stat per section coloured by its module accent', () => {
    const w = mount(MeKpiTiles, { props: { overview }, global: { stubs: { AppStatCard } } })
    const stats = w.findAll('.stat')
    expect(stats).toHaveLength(3)
    expect(stats[0]!.text()).toBe('Open tasks:4')
    expect(stats[0]!.classes().join(' ')).toContain('violet') // task module colour
    expect(stats[1]!.classes().join(' ')).toContain('orange') // project module colour
    expect(stats[2]!.classes().join(' ')).toContain('fuchsia') // campaign module colour
  })
})
