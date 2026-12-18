// @vitest-environment nuxt
/**
 * PartnerTags — the rail's Tags section, mirroring `ProjectTags`: the shared `RecordTagsCard` as a bare rail
 * section (no card of its own — the rail draws the dividers), gated on partners manage. A reader with nothing to
 * read gets no section; a manager always gets it, to add the first tag.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
const perms = vi.hoisted(() => ({ value: [] as string[] }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (p: string) => perms.value.includes(p),
}))
mockNuxtImport('useApi', () => () => ({ get: vi.fn().mockResolvedValue([]), put: vi.fn() }))

import PartnerTags from '~~/layers/partners/components/PartnerTags.vue'
import { partnerDetail } from './fixtures/partner-detail'

const URGENT = { id: 't-urgent', name: 'Urgent' }

async function mountTags(overrides: Record<string, unknown> = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  return mountSuspended(PartnerTags, {
    props: { partner: partnerDetail(overrides as never) },
    global: { plugins: [pinia] },
  })
}

beforeEach(() => {
  perms.value = []
})

describe('PartnerTags', () => {
  it('gives a manager the section with "Tags · N", "+ Tag" and the hint, even with no tags', async () => {
    perms.value = ['srm:partners.manage']
    const w = await mountTags()

    expect(w.find('[data-test="tags-title"]').text()).toBe('Tags · 0')
    expect(w.find('[data-test="tags-add"]').exists()).toBe(true)
    expect(w.text()).toContain('Staff-only · drives list filters')
  })

  it('renders as a bare rail section, not a card of its own', async () => {
    perms.value = ['srm:partners.manage']
    const w = await mountTags()

    // The root IS the shared section — the rail's divided list draws the borders.
    expect(w.find('[data-test="record-tags"]').exists()).toBe(true)
    expect(w.findComponent({ name: 'AppCard' }).exists()).toBe(false)
  })

  it('shows a reader the tags read-only', async () => {
    perms.value = ['srm:partners.read']
    const w = await mountTags({ tags: [URGENT] })

    expect(w.find('[data-test="tags-title"]').text()).toBe('Tags · 1')
    expect(w.findAll('[data-test="tag-chip"]')).toHaveLength(1)
    expect(w.find('[data-test="tags-add"]').exists()).toBe(false)
    expect(w.find('[data-test="tag-remove"]').exists()).toBe(false)
  })

  it('renders nothing for a reader when the partner has no tags', async () => {
    perms.value = ['srm:partners.read']
    const w = await mountTags()

    expect(w.find('[data-test="record-tags"]').exists()).toBe(false)
  })
})
