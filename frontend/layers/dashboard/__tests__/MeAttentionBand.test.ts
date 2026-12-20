import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import { defineComponent, h } from 'vue'
import MeAttentionBand from '~~/layers/dashboard/components/MeAttentionBand.vue'
import type { AttentionItem } from '~~/layers/dashboard/composables/useMeDashboard'

const NuxtLink = defineComponent({ props: { to: { type: String, default: '' } }, setup: (p, { slots }) => () => h('a', { href: p.to }, slots.default?.()) })
const AppCard = defineComponent({ setup: (_, { slots }) => () => h('div', slots.default?.()) })
const AppStatusChip = defineComponent({ props: { label: String, tone: String }, setup: p => () => h('span', { class: `chip ${p.tone}` }, p.label) })

/**
 * All three collaborators go in `stubs`, not `global.components`.
 *
 * Nuxt's component auto-import (unplugin-vue-components, wired through
 * `@nuxt/test-utils/config`) rewrites `<AppCard>` / `<AppStatusChip>` into
 * static imports of the REAL components at transform time — the same
 * mechanism that defeats `vi.stubGlobal` for composables. `global.components`
 * only extends the runtime resolution registry, which a statically-imported
 * child never consults, so it silently renders the real component instead of
 * the fixture. `global.stubs` matches by the child's inferred SFC name and
 * intercepts regardless of how it was resolved — verified by printing
 * `wrapper.html()`: with `components`, the real AppStatusChip markup came out
 * (no `.chip` class); with `stubs`, the fixture did.
 */
function mountBand(items: AttentionItem[]) {
  return mount(MeAttentionBand, { props: { items }, global: { stubs: { NuxtLink, AppCard, AppStatusChip } } })
}

describe('MeAttentionBand', () => {
  it('renders nothing when there are no items', () => {
    expect(mountBand([]).text()).toBe('')
  })

  it('renders a chip per item with its tone and link', () => {
    const w = mountBand([
      { kind: 'task', count: 1, label: '1 task overdue', tone: 'danger', to: '/tasks' },
      { kind: 'project', count: 1, label: '1 project delayed', tone: 'warn', to: '/projects' },
    ])
    const chips = w.findAll('.chip')
    expect(chips).toHaveLength(2)
    expect(chips[0]!.text()).toBe('1 task overdue')
    expect(chips[0]!.classes()).toContain('danger')
    expect(w.findAll('a[href="/tasks"]')).toHaveLength(1)
  })
})
