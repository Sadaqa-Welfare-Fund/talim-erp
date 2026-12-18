// @vitest-environment nuxt
/**
 * CampaignStatusActions on a phone (`sheet`): the More button opens a bottom sheet naming the
 * current status and listing each legal move with what it does. Archive still confirms first.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent } from 'vue'

const confirmMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: async () => ({}) }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))
mockNuxtImport('useAppConfirm', () => () => ({ require: confirmMock }))
mockNuxtImport('useAppToast', () => () => ({ success: vi.fn(), error: vi.fn() }))

import CampaignStatusActions from '~~/layers/campaigns/components/CampaignStatusActions.vue'
import { useCampaignStore } from '~~/layers/campaigns/stores/useCampaignStore'
import type { CampaignDetail } from '~~/layers/campaigns/types/campaign'

const campaign = {
  id: 'c1',
  name: 'Ramadan Appeal 2027',
  status: { id: 'Draft', name: 'Draft', code: null },
} as CampaignDetail

const SheetStub = defineComponent({
  name: 'USlideover',
  props: { open: Boolean, title: String },
  emits: ['update:open'],
  template: '<div v-if="open" data-test="sheet"><p>{{ title }}</p><slot name="description" /><slot name="body" /></div>',
})

async function mountSheet() {
  const pinia = createPinia()
  setActivePinia(pinia)
  const w = await mountSuspended(CampaignStatusActions, {
    props: { campaign, sheet: true },
    global: { plugins: [pinia], stubs: { USlideover: SheetStub } },
  })
  await w.find('button[aria-label="Change status"]').trigger('click')
  return w
}

beforeEach(() => {
  confirmMock.mockReset()
})

describe('CampaignStatusActions as a sheet', () => {
  it('opens a sheet naming the current status', async () => {
    const sheet = (await mountSheet()).find('[data-test="sheet"]')
    expect(sheet.text()).toContain('Change status')
    expect(sheet.text()).toContain('Now: Draft')
  })

  it('lists each legal move with what it does', async () => {
    const options = (await mountSheet()).findAll('[data-test="status-option"]')
    expect(options.map((o) => o.find('[data-test="status-option-label"]').text())).toEqual(['Plan', 'Activate', 'Archive'])
    expect(options[0]!.text()).toContain('Dates and projects are set; not running yet')
  })

  it('applies a move straight away', async () => {
    const w = await mountSheet()
    const store = useCampaignStore()
    const change = vi.spyOn(store, 'changeStatus').mockResolvedValue({ isSuccess: true } as never)
    await w.findAll('[data-test="status-option"]')[0]!.trigger('click')
    await flushPromises()
    expect(change).toHaveBeenCalledWith('c1', 'Planned')
    expect(w.find('[data-test="sheet"]').exists()).toBe(false)
  })

  it('confirms before archiving', async () => {
    const w = await mountSheet()
    const change = vi.spyOn(useCampaignStore(), 'changeStatus')
    await w.findAll('[data-test="status-option"]')[2]!.trigger('click')
    expect(confirmMock).toHaveBeenCalled()
    expect(change).not.toHaveBeenCalled()
  })
})
