// @vitest-environment nuxt
/**
 * The lead card of a stat row names its module: a 3px top edge in the module
 * colour. Status cards carry no edge — their colour is the icon's alone.
 */
import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import AppStatCard from '~~/layers/shared/components/AppStatCard.vue'
import { entity, entityEdge } from '~~/layers/shared/theme/tokens'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const base = { label: 'All campaigns', value: 4, icon: 'i-lucide-megaphone' }

describe('AppStatCard module edge', () => {
  it('draws a 3px top edge in the module colour on the accented (lead) card', async () => {
    const w = await mountSuspended(AppStatCard, { props: { ...base, accent: entity.campaign } })
    const cls = w.classes()
    expect(cls).toContain('border-t-[3px]')
    for (const c of entityEdge.campaign.split(' ')) expect(cls).toContain(c)
  })

  it('draws no edge on a status card', async () => {
    const w = await mountSuspended(AppStatCard, { props: { ...base, label: 'Active', tone: 'success' } })
    expect(w.classes()).not.toContain('border-t-[3px]')
  })

  it('has an edge colour for every entity, light and dark', () => {
    expect(Object.keys(entityEdge).sort()).toEqual(Object.keys(entity).sort())
    for (const v of Object.values(entityEdge)) expect(v).toMatch(/^border-t-[a-z]+-\d{3}! dark:border-t-[a-z]+-\d{3}!$/)
  })

  it('no longer carries the share rule', () => {
    const src = readFileSync(join(__dirname, '..', 'components', 'AppStatCard.vue'), 'utf8')
    expect(src).not.toMatch(/\bshare(Of)?\b|statShare/)
  })
})
