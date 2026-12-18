// @vitest-environment nuxt
/**
 * CampaignProfile — the campaign's facts, each said once: the run, Details (manager, type,
 * length), Tags, About and a quiet record line. On a desktop it fills the rail under
 * `CampaignIdentity`; on a phone (`compact`) it is the About tab, and the run stays up top with
 * the identity instead.
 *
 * Tags by name are pinned in `campaignTags.test.ts`; the record line's no-identifier rule in
 * `auditStampDisplay.test.ts`.
 */
import { describe, expect, it } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

import CampaignProfile from '~~/layers/campaigns/components/CampaignProfile.vue'
import type { CampaignDetail } from '~~/layers/campaigns/types/campaign'

function campaign(overrides: Partial<CampaignDetail> = {}): CampaignDetail {
  return {
    id: 'c1',
    name: 'Ramadan Appeal 2027',
    campaignType: { id: 'ct1', name: 'Seasonal appeal', code: null },
    startDate: '2027-01-15T00:00:00',
    endDate: '2027-01-29T00:00:00',
    status: { id: 'Draft', name: 'Draft', code: null },
    manager: { id: 'u1', name: 'Felipe Assis' },
    createdOnUtc: '2026-12-01T09:00:00Z',
    description: 'Iftar meals and family food packs across the last two weeks of Ramadan.',
    tags: [],
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

const mountProfile = (c: CampaignDetail, compact = false) =>
  mountSuspended(CampaignProfile, { props: { campaign: c, compact } })

describe('CampaignProfile', () => {
  it('shows the run in the rail', async () => {
    const w = await mountProfile(campaign())
    expect(w.find('[data-test="campaign-run"]').exists()).toBe(true)
  })

  it('leaves the run out on a phone, where it heads the page', async () => {
    const w = await mountProfile(campaign(), true)
    expect(w.find('[data-test="campaign-run"]').exists()).toBe(false)
  })

  it('lists the manager, the type and how long it runs', async () => {
    const details = (await mountProfile(campaign())).find('[data-test="campaign-details"]').text()
    expect(details).toContain('Felipe Assis')
    expect(details).toContain('Seasonal appeal')
    expect(details).toContain('15 days')
  })

  it('says when no manager is assigned', async () => {
    const details = (await mountProfile(campaign({ manager: null }))).find('[data-test="campaign-details"]').text()
    expect(details).toContain('Not assigned')
  })

  it('shows the description under About, and no About when there is none', async () => {
    expect((await mountProfile(campaign())).text()).toContain('Iftar meals and family food packs')
    expect((await mountProfile(campaign({ description: null }))).text()).not.toContain('About')
  })

  it('says a never-edited campaign has not been edited since it was created', async () => {
    const record = (await mountProfile(campaign())).find('[data-test="campaign-record"]').text()
    expect(record).toContain('Created 01/12/2026')
    expect(record).toContain('Not edited since')
  })

  it('names the last edit when there was one', async () => {
    const w = await mountProfile(campaign({ lastModifiedOnUtc: '2026-12-03T10:00:00Z' }))
    expect(w.find('[data-test="campaign-record"]').text()).toContain('Last edited 03/12/2026')
  })
})
