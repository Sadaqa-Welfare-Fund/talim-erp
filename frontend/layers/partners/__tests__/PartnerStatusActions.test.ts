// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { defineComponent } from 'vue'
import { createPinia, setActivePinia } from 'pinia'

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

const perms = vi.hoisted(() => ({ value: ['srm:partners.manage'] as string[] }))
const confirmRequire = vi.hoisted(() => vi.fn())
const successToast = vi.hoisted(() => vi.fn())

mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (p: string) => perms.value.includes(p),
}))
mockNuxtImport('useApi', () => () => ({ get: vi.fn(), post: vi.fn(), put: vi.fn() }))
mockNuxtImport('useAppConfirm', () => () => ({ require: confirmRequire }))
mockNuxtImport('useAppToast', () => () => ({
  success: successToast,
  error: vi.fn(),
  info: vi.fn(),
  warn: vi.fn(),
}))

import PartnerStatusActions from '~~/layers/partners/components/PartnerStatusActions.vue'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import type { PartnerDetail } from '~~/layers/partners/types/partner'

interface MenuItem { label: string, icon: string, severity: string, onSelect: () => void }

/**
 * THE MENU IS STUBBED so its `items` can be read as data. The real
 * UDropdownMenu renders its items into a portal on `document.body` only while
 * open, which would turn every assertion about WHICH MOVES ARE OFFERED — the
 * whole subject of this file — into an assertion about overlay lifecycle. The
 * stub still renders its trigger, so the button's own rules stay testable.
 */
const DropdownMenuStub = defineComponent({
  name: 'UDropdownMenu',
  props: { items: { type: Array, default: () => [] } },
  setup: (_props, { slots }) => () => slots.default?.(),
})

function partner(status = 'Active', overrides: Record<string, unknown> = {}): PartnerDetail {
  return {
    id: 'p1',
    name: 'Crescent Relief Foundation',
    status: { id: status, name: status, code: null },
    ...overrides,
  } as unknown as PartnerDetail
}

async function mountActions(p: PartnerDetail = partner()) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = usePartnerStore()
  const changeStatus = vi.spyOn(store, 'changeStatus').mockResolvedValue({ isSuccess: true, data: p })
  const wrapper = await mountSuspended(PartnerStatusActions, {
    props: { partner: p },
    global: { plugins: [pinia], stubs: { UDropdownMenu: DropdownMenuStub } },
  })
  // UDropdownMenu takes either a flat list or groups; flatten so a test reads
  // the entries in order whichever shape the component builds.
  const items = () => ((wrapper.findComponent(DropdownMenuStub).props('items') ?? []) as (MenuItem | MenuItem[])[]).flat()
  return { wrapper, changeStatus, items }
}

/** Invokes the menu entry carrying `label`, as a click on it would. */
function choose(items: () => MenuItem[], label: string) {
  const item = items().find((i) => i.label === label)
  if (!item) throw new Error(`No "${label}" in [${items().map((i) => i.label).join(', ')}]`)
  item.onSelect()
}

beforeEach(() => {
  perms.value = ['srm:partners.manage']
  confirmRequire.mockReset()
  successToast.mockReset()
})

describe('PartnerStatusActions', () => {
  it('offers nothing to a reader', async () => {
    perms.value = ['srm:partners.read']

    expect((await mountActions()).wrapper.find('button').exists()).toBe(false)
  })

  it('offers nothing when no move is legal', async () => {
    // Not a dead disabled control. An unrecognised status yields no
    // transitions, which is also how a status added server-side lands here.
    expect((await mountActions(partner('Unknown'))).wrapper.find('button').exists()).toBe(false)
  })

  it('lists only the moves legal from the current status', async () => {
    const { items } = await mountActions(partner('Active'))

    expect(items().map((i) => i.label)).toEqual(['Suspend', 'Archive'])
  })

  it('names the move by its origin, not just its target', async () => {
    // `→ Active` is a restore from Archived and an activation from Draft. Same
    // target, different act, so the same label would misdescribe one of them.
    expect((await mountActions(partner('Archived'))).items().map((i) => i.label)).toEqual(['Restore'])
    expect((await mountActions(partner('Draft'))).items().map((i) => i.label)).toEqual(['Activate', 'Archive'])
  })

  it('applies a move that takes nothing away without asking', async () => {
    const { changeStatus, items } = await mountActions(partner('Suspended'))

    choose(items, 'Activate')
    await Promise.resolve()

    // Confirming every move trains users to dismiss dialogs, which is what
    // makes the confirmation on Archive worth anything.
    expect(confirmRequire).not.toHaveBeenCalled()
    expect(changeStatus).toHaveBeenCalledWith('p1', 'Active')
    expect(successToast).toHaveBeenCalledWith('Partner activated', 'Crescent Relief Foundation')
  })

  it('sends nothing until a restricting move is confirmed', async () => {
    const { changeStatus, items } = await mountActions(partner('Active'))

    choose(items, 'Archive')

    expect(confirmRequire).toHaveBeenCalledTimes(1)
    expect(changeStatus).not.toHaveBeenCalled()
  })

  it('names the partner and states the consequence in the confirmation', async () => {
    const { items } = await mountActions(partner('Active'))

    choose(items, 'Suspend')

    const [options] = confirmRequire.mock.calls[0]!
    expect(options.header).toBe('Suspend Crescent Relief Foundation?')
    expect(options.message).toContain('cannot receive new projects')
    // Suspension is reversible, and saying so is what separates this dialog
    // from the MoU's — which says the opposite about an act that is not.
    expect(options.message).toContain('later')
    expect(options.acceptLabel).toBe('Suspend')
  })

  it('applies the move once the confirmation is accepted', async () => {
    const { changeStatus, items } = await mountActions(partner('Active'))
    choose(items, 'Archive')

    await confirmRequire.mock.calls[0]![0].accept()

    expect(changeStatus).toHaveBeenCalledWith('p1', 'Archived')
    expect(successToast).toHaveBeenCalledWith('Partner archived', 'Crescent Relief Foundation')
  })

  it('stays quiet when the transition is rejected', async () => {
    const { changeStatus, items } = await mountActions(partner('Suspended'))
    changeStatus.mockResolvedValue({ isSuccess: false, error: 'Stale status' })

    choose(items, 'Activate')
    await Promise.resolve()

    // The store already toasted the server's reason and refetched the partner,
    // which recomputes this menu. A success toast on top would contradict it.
    expect(successToast).not.toHaveBeenCalled()
  })

  it('sends one transition however many times the entry is chosen', async () => {
    const { changeStatus, items } = await mountActions(partner('Suspended'))
    let release: (v: unknown) => void = () => {}
    changeStatus.mockReturnValue(new Promise((resolve) => { release = resolve }) as never)

    choose(items, 'Activate')
    choose(items, 'Activate')
    choose(items, 'Activate')

    expect(changeStatus).toHaveBeenCalledTimes(1)
    release({ isSuccess: true, data: partner() })
  })
})
