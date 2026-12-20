// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { flushPromises } from '@vue/test-utils'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()` — which in this
// nuxt-environment sandbox never settles, hanging the whole file's
// `beforeAll` (see UserMenu.test.ts for the same fix). This component has
// nothing to do with auth; this just clears the runway so its own tests can
// mount at all.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

// The store fetches through useApi; stub it so nothing hits the network.
const getMock = vi.hoisted(() => vi.fn(() => Promise.resolve({
  items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0,
})))
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import PartnerFilters from '~~/layers/partners/components/PartnerFilters.vue'
import { usePartnersStore } from '~~/layers/partners/stores/usePartnersStore'

// One pinia shared between the mounted component and the test's store handle,
// so a mutation in the test is the same instance the component reads.
async function mountFilters() {
  const pinia = createPinia()
  setActivePinia(pinia)
  const wrapper = await mountSuspended(PartnerFilters, {
    global: {
      plugins: [pinia],
    },
    attachTo: document.body,
  })
  return { wrapper, store: usePartnersStore() }
}

beforeEach(() => {
  getMock.mockClear()
  document.body.innerHTML = ''
})

type Vm = {
  open: boolean
  activeCount: number
  draft: {
    riskLevel: string | null
    partnerTypeId: string | null
    mouSigned: boolean | undefined
    countryIds: string[]
    tagIds: string[]
    sort: string | null
  }
  mouChoice: 'all' | 'yes' | 'no'
  apply: () => Promise<void>
  cancel: () => void
  clearDraft: () => void
}
const vmOf = (w: { vm: unknown }) => w.vm as Vm

async function openPopover(wrapper: { vm: unknown, $nextTick?: unknown }) {
  vmOf(wrapper).open = true
  await flushPromises()
}

/**
 * The trigger badge counts active GROUPS in the store — what the list is
 * filtered by now, not what the open popover holds. Status lives in the bar
 * and order narrows nothing, so neither counts.
 */
describe('PartnerFilters trigger badge', () => {
  it('is absent when no filter in the popover is active', async () => {
    const { wrapper } = await mountFilters()
    expect(vmOf(wrapper).activeCount).toBe(0)
  })

  it('counts one per active GROUP, not per value', async () => {
    const { wrapper, store } = await mountFilters()
    store.countryIds = ['kenya', 'uganda'] // two values, one group
    store.languageIds = ['sw']
    await wrapper.vm.$nextTick()

    expect(vmOf(wrapper).activeCount).toBe(2)
  })

  it('counts risk and type, which now live in the popover', async () => {
    const { wrapper, store } = await mountFilters()
    store.riskLevel = 'High'
    store.partnerTypeId = 'ngo'
    await wrapper.vm.$nextTick()

    expect(vmOf(wrapper).activeCount).toBe(2)
  })

  it('counts neither status nor order', async () => {
    const { wrapper, store } = await mountFilters()
    store.status = 'Active'
    store.sortBy = 'name'
    store.sortDirection = 'desc'
    await wrapper.vm.$nextTick()

    expect(vmOf(wrapper).activeCount).toBe(0)
  })

  it('counts mouSigned=false as an active group', async () => {
    const { wrapper, store } = await mountFilters()
    store.mouSigned = false
    await wrapper.vm.$nextTick()

    expect(vmOf(wrapper).activeCount).toBe(1)
  })
})

/**
 * A DRAFT, applied at once. The popover edits a copy seeded from the store when
 * it opens; nothing reaches the store or the network until Apply, and Cancel
 * throws the copy away.
 */
describe('PartnerFilters draft', () => {
  it('seeds the draft from the store when it opens', async () => {
    const { wrapper, store } = await mountFilters()
    store.riskLevel = 'High'
    store.countryIds = ['kenya']
    store.sortBy = 'name'
    store.sortDirection = 'desc'

    await openPopover(wrapper)

    const { draft } = vmOf(wrapper)
    expect(draft.riskLevel).toBe('High')
    expect(draft.countryIds).toEqual(['kenya'])
    expect(draft.sort).toBe('name:desc')
  })

  it('editing the draft leaves the store and the network alone', async () => {
    const { wrapper, store } = await mountFilters()
    await openPopover(wrapper)
    getMock.mockClear()

    const vm = vmOf(wrapper)
    vm.draft.riskLevel = 'Critical'
    vm.draft.countryIds = ['kenya']
    vm.mouChoice = 'no'
    await flushPromises()

    expect(store.riskLevel).toBeNull()
    expect(store.countryIds).toEqual([])
    expect(store.mouSigned).toBeUndefined()
    expect(getMock).not.toHaveBeenCalled()
  })

  it('the draft does not share arrays with the store', async () => {
    const { wrapper, store } = await mountFilters()
    store.countryIds = ['kenya']
    await openPopover(wrapper)

    vmOf(wrapper).draft.countryIds.push('uganda')

    expect(store.countryIds).toEqual(['kenya'])
  })

  it('apply writes every field and order, then fetches ONCE from page 1', async () => {
    const { wrapper, store } = await mountFilters()
    store.pageNumber = 3
    await openPopover(wrapper)
    getMock.mockClear()

    const vm = vmOf(wrapper)
    vm.draft.riskLevel = 'High'
    vm.draft.partnerTypeId = 'ngo'
    vm.draft.countryIds = ['kenya']
    vm.draft.tagIds = ['tag-a']
    vm.draft.sort = 'assessmentScore:desc'
    vm.mouChoice = 'yes'
    await vm.apply()

    expect(store.riskLevel).toBe('High')
    expect(store.partnerTypeId).toBe('ngo')
    expect(store.countryIds).toEqual(['kenya'])
    expect(store.tagIds).toEqual(['tag-a'])
    expect(store.mouSigned).toBe(true)
    expect(store.sortBy).toBe('assessmentScore')
    expect(store.sortDirection).toBe('desc')
    const listCalls = (getMock.mock.calls as unknown as [string, unknown][]).filter(([u]) => u === '/api/partners')
    expect(listCalls).toHaveLength(1)
    expect(listCalls[0]![1]).toEqual(expect.objectContaining({
      riskLevel: 'High', sortBy: 'assessmentScore', sortDirection: 'desc', pageNumber: 1,
    }))
  })

  it('apply closes the popover', async () => {
    const { wrapper } = await mountFilters()
    await openPopover(wrapper)

    await vmOf(wrapper).apply()

    expect(vmOf(wrapper).open).toBe(false)
  })

  it('apply with no order clears the order', async () => {
    const { wrapper, store } = await mountFilters()
    store.sortBy = 'name'
    store.sortDirection = 'asc'
    await openPopover(wrapper)

    vmOf(wrapper).draft.sort = null
    await vmOf(wrapper).apply()

    expect(store.sortBy).toBeNull()
    expect(store.sortDirection).toBeNull()
  })

  it('apply leaves status and search alone — they belong to the bar', async () => {
    const { wrapper, store } = await mountFilters()
    store.status = 'Active'
    store.search = 'acme'
    await openPopover(wrapper)

    await vmOf(wrapper).apply()

    expect(store.status).toBe('Active')
    expect(store.search).toBe('acme')
  })

  it('cancel discards the draft, closes, and fetches nothing', async () => {
    const { wrapper, store } = await mountFilters()
    await openPopover(wrapper)
    getMock.mockClear()

    const vm = vmOf(wrapper)
    vm.draft.riskLevel = 'High'
    vm.cancel()
    await flushPromises()

    expect(vm.open).toBe(false)
    expect(store.riskLevel).toBeNull()
    expect(getMock).not.toHaveBeenCalled()

    await openPopover(wrapper)
    expect(vm.draft.riskLevel).toBeNull()
  })

  it('clearDraft empties the popover fields but waits for apply', async () => {
    const { wrapper, store } = await mountFilters()
    store.riskLevel = 'High'
    store.tagIds = ['tag-a']
    store.sortBy = 'name'
    store.sortDirection = 'desc'
    await openPopover(wrapper)
    getMock.mockClear()

    const vm = vmOf(wrapper)
    vm.clearDraft()

    expect(vm.draft.riskLevel).toBeNull()
    expect(vm.draft.tagIds).toEqual([])
    expect(vm.draft.sort).toBeNull()
    expect(store.riskLevel).toBe('High')
    expect(getMock).not.toHaveBeenCalled()
  })

  it('MoU choice proxies the draft tri-state', async () => {
    const { wrapper, store } = await mountFilters()
    store.mouSigned = false
    await openPopover(wrapper)

    const vm = vmOf(wrapper)
    expect(vm.mouChoice).toBe('no')
    vm.mouChoice = 'all'
    expect(vm.draft.mouSigned).toBeUndefined()
  })
})

describe('PartnerFilters content', () => {
  it('holds Risk, Type and Order by, but not Status', async () => {
    const { wrapper } = await mountFilters()
    await openPopover(wrapper)

    const text = document.body.querySelector('[data-slot="content"]')?.textContent ?? ''
    expect(text).toContain('Risk')
    expect(text).toContain('Partner type')
    expect(text).toContain('Order by')
    expect(text).not.toContain('Status')
    expect(text).toContain('Cancel')
    expect(text).toContain('Apply')
  })
})

/**
 * The catalogue pickers sit inside the popover, and both are portalled to
 * `document.body` as SIBLINGS. A pick in a picker's dropdown lands outside the
 * popover's own DOM; it must still count as inside, or every pick would close
 * the popover and lose the live-apply loop it exists for.
 */
describe('PartnerFilters popover', () => {
  it('stays open when an option is picked from a picker inside it', async () => {
    getMock.mockImplementation(((url: string) => url.includes('catalogue')
      ? Promise.resolve({ country: [{ id: 'kenya', name: 'Kenya', code: null }] })
      : Promise.resolve({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })) as never)
    const { wrapper, store } = await mountFilters()
    await wrapper.find('button').trigger('click')
    await flushPromises()
    const popover = () => document.body.querySelector('[data-slot="content"]')
    expect(popover()?.textContent).toContain('Countries')

    const picker = [...popover()!.querySelectorAll<HTMLElement>('button')].find((b) => b.textContent?.includes('Any country'))!
    picker.click()
    await flushPromises()
    const option = [...document.body.querySelectorAll<HTMLElement>('[role="option"]')].find((o) => o.textContent?.includes('Kenya'))
    expect(option).toBeDefined()
    option!.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0 }))
    option!.click()
    await flushPromises()

    expect(vmOf(wrapper).draft.countryIds).toEqual(['kenya'])
    expect(store.countryIds).toEqual([])
    expect(popover()?.textContent).toContain('Countries')
  })
})

/**
 * A filter holds ids only, and the directory lists active tags only. A tag retired while selected — or arriving
 * through a shared link — must still show up as a labelled choice, or it cannot be deselected on its own.
 */
describe('PartnerFilters tags', () => {
  it('labels a selected tag the directory no longer offers', async () => {
    getMock.mockImplementation(((url: string) => url.includes('catalogue')
      ? Promise.resolve({ tag: [{ id: 't1', name: 'Donor', code: null }] })
      : Promise.resolve({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })) as never)
    const { wrapper, store } = await mountFilters()
    store.hydrateFromQuery({ tagIds: ['t-old'] })
    await openPopover(wrapper)

    const text = document.body.querySelector('[data-slot="content"]')?.textContent ?? ''
    expect(text).toContain('(retired)')
    expect(text).not.toContain('t-old')
  })
})
