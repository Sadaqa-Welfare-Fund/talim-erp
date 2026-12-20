// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

import TagChips from '~~/layers/shared/components/TagChips.vue'
import type { CatalogueItem } from '~~/layers/shared/types/catalogue'

const tag = (name: string): CatalogueItem => ({ id: `id-${name}`, name, code: null })

describe('TagChips', () => {
  it('renders one chip per tag, in order', async () => {
    const w = await mountSuspended(TagChips, { props: { tags: [tag('Water'), tag('Health')] } })

    const chips = w.findAll('[data-testid="tag-chip"]')
    expect(chips.map(c => c.text())).toEqual(['Water', 'Health'])
  })

  it('renders nothing for an empty list', async () => {
    const w = await mountSuspended(TagChips, { props: { tags: [] } })

    expect(w.find('[data-testid="tag-chips"]').exists()).toBe(false)
  })

  it('renders nothing when tags are missing', async () => {
    const w = await mountSuspended(TagChips, { props: { tags: undefined } })

    expect(w.find('[data-testid="tag-chips"]').exists()).toBe(false)
  })

  it('caps at max and names the hidden tags on a +N chip', async () => {
    const w = await mountSuspended(TagChips, {
      props: { tags: [tag('A'), tag('B'), tag('C'), tag('D')], max: 2 },
    })

    expect(w.findAll('[data-testid="tag-chip"]').map(c => c.text())).toEqual(['A', 'B'])
    const more = w.find('[data-testid="tag-chips-more"]')
    expect(more.text()).toBe('+2')
    expect(more.attributes('title')).toBe('C, D')
  })

  it('shows every tag and no +N chip when within max', async () => {
    const w = await mountSuspended(TagChips, { props: { tags: [tag('A'), tag('B')], max: 3 } })

    expect(w.findAll('[data-testid="tag-chip"]')).toHaveLength(2)
    expect(w.find('[data-testid="tag-chips-more"]').exists()).toBe(false)
  })
})
