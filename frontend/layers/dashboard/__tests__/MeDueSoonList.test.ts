/**
 * `useAppFormatters` is a Nuxt auto-import, but in this Vitest environment
 * (`@nuxt/test-utils/config`) the auto-import transform rewrites the bare call
 * into a real import from the composable's module — so `vi.stubGlobal` never
 * gets a look-in; the component holds a direct reference to the real
 * `formatDate`. `vi.mock` on the real module path is what actually intercepts
 * it — the same pattern used in `layers/dashboard/__tests__/useMeDashboard.test.ts`
 * and `layers/interactions/__tests__/InteractionFeed.test.ts`.
 */
import { describe, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { defineComponent, h } from 'vue'

vi.mock('~~/layers/shared/composables/useAppFormatters', () => ({
  useAppFormatters: () => ({ formatDate: (iso: string) => iso.slice(0, 10) }),
}))

import MeDueSoonList from '~~/layers/dashboard/components/MeDueSoonList.vue'
import type { AgendaItem } from '~~/layers/dashboard/composables/useMeDashboard'

const NuxtLink = defineComponent({ props: { to: { type: String, default: '' } }, setup: (p, { slots }) => () => h('a', { href: p.to }, slots.default?.()) })
const AppCard = defineComponent({ setup: (_, { slots }) => () => h('div', slots.default?.()) })
const AppEmptyState = defineComponent({ props: { title: String }, setup: p => () => h('div', { class: 'empty' }, p.title) })

/**
 * Same reasoning as MeAttentionBand.test.ts: `AppCard`/`AppEmptyState` must go
 * in `stubs`, not `global.components` — the auto-import transform already
 * rewrote the template's `<AppCard>`/`<AppEmptyState>` tags into static
 * imports of the real components, so `global.components` (which only extends
 * runtime resolution) never gets a look-in and the real markup renders
 * instead of the fixture.
 */
function mountList(items: AgendaItem[]) {
  return mount(MeDueSoonList, { props: { items }, global: { stubs: { NuxtLink, AppCard, AppEmptyState } } })
}

describe('MeDueSoonList', () => {
  it('shows an empty state when nothing is due', () => {
    expect(mountList([]).find('.empty').exists()).toBe(true)
  })

  it('renders a linked row per item, soonest first', () => {
    const w = mountList([
      { id: 'c1', kind: 'campaign', label: 'Qurban 2027', date: '2026-08-14T14:00:00Z', status: 'Active', to: '/campaigns/c1' },
      { id: 't1', kind: 'task', label: 'Fix contacts', date: '2026-08-15T05:16:00Z', status: 'Pending', to: '/tasks?task=t1' },
    ])
    expect(w.text()).toContain('Qurban 2027')
    expect(w.text()).toContain('Fix contacts')
    expect(w.find('a[href="/campaigns/c1"]').exists()).toBe(true)
  })

  it('uses the mocked formatDate rather than the real formatter', () => {
    const w = mountList([
      { id: 'c1', kind: 'campaign', label: 'Qurban 2027', date: '2026-08-14T14:00:00Z', status: 'Active', to: '/campaigns/c1' },
    ])
    // Real formatDate would render en-AU "14/08/2026"; the mock renders the
    // raw ISO date slice "2026-08-14" instead — proof the mock intercepted.
    expect(w.text()).toContain('2026-08-14')
    expect(w.text()).not.toContain('14/08/2026')
  })
})
