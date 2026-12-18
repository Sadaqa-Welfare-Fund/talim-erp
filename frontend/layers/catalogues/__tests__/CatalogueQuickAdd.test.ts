// @vitest-environment nuxt
/**
 * Change 6 of the inline catalogue create (2026-12-01): the code-carrying catalogues — campaign type, country,
 * currency — cannot be created from what was typed in a field (the code cannot be derived), so a field's empty
 * state offers an "Add" button that opens the Catalogues screen's own `CatalogueRowModal` instead.
 *
 * Two pieces: `CatalogueQuickAddEmpty` sits in the menu's `#empty` slot (inside the popover, which unmounts when it
 * closes), and `CatalogueQuickAdd` wraps the field and owns the dialog, so the dialog outlives the popover. The
 * test mounts the wrapper around the empty state directly — the menu between them only forwards a slot.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent, h } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const toastInfo = vi.hoisted(() => vi.fn())
const toastSuccess = vi.hoisted(() => vi.fn())
const permissions = vi.hoisted(() => new Set<string>())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, put: vi.fn(), del: vi.fn() }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: (key: string) => permissions.has(key) }))
mockNuxtImport('useAppToast', () => () => ({ info: toastInfo, success: toastSuccess, error: vi.fn(), warn: vi.fn() }))

import CatalogueQuickAdd from '~~/layers/catalogues/components/CatalogueQuickAdd.vue'
import CatalogueQuickAddEmpty from '~~/layers/catalogues/components/CatalogueQuickAddEmpty.vue'
import { CATALOGUE_ROUTES } from '~~/layers/catalogues/constants/catalogue-routes'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import { ModalStub } from '~~/tests/helpers/modal-stub'

const LIST = CATALOGUE_ROUTES.list('campaign-types')

function row(id: string, name: string, code: string, isActive = true) {
  return { id, name, code, isActive, createdOnUtc: '2026-01-01T00:00:00Z', createdBy: null, lastModifiedOnUtc: null, lastModifiedBy: null }
}

/** The campaign types the server holds; a POST adds to it. */
let held: ReturnType<typeof row>[] = []

/** The wrapper around a field whose empty state is showing, with `search` typed in it. */
function harness(search: string, onCreated: (rows: { id: string, code?: string | null }[]) => void) {
  return defineComponent({
    setup: () => () => h(
      CatalogueQuickAdd,
      { catalogue: 'campaignType', onCreated },
      { default: () => h(CatalogueQuickAddEmpty, { search }) },
    ),
  })
}

let created: { id: string, code?: string | null }[][] = []

async function mountAdd(props: { search?: string } = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  created = []
  const w = await mountSuspended(harness(props.search ?? '', rows => created.push(rows)), {
    global: { plugins: [pinia], stubs: { UModal: ModalStub } },
  })
  await flushPromises()
  return w
}
type Wrapper = Awaited<ReturnType<typeof mountAdd>>

const buttonBy = (w: Wrapper, label: string) =>
  w.findAll('button[data-slot="base"]').find(b => b.text() === label)

/** Presses Add. The real modal fires `enter` on every open, the stub only on mount — so the open is replayed. */
async function pressAdd(w: Wrapper) {
  await buttonBy(w, 'Add')!.trigger('click')
  w.findComponent({ name: 'UModal' }).vm.$emit('enter')
  await flushPromises()
}

async function openAndSubmit(w: Wrapper, name: string, code: string) {
  await pressAdd(w)
  const inputs = w.findAll('input')
  await inputs[0]!.setValue(name)
  await inputs[1]!.setValue(code)
  await w.findAll('button[data-slot="base"]').find(b => b.find('[name="i-lucide-check"]').exists())!.trigger('click')
  await flushPromises()
}

beforeEach(() => {
  held = [row('ct-1', 'Ramadan', 'RAM')]
  getMock.mockReset().mockImplementation(async (url: string) => {
    if (url === LIST) return [...held]
    return []
  })
  postMock.mockReset().mockImplementation(async (_url: string, body: { name: string, code: string }[]) => {
    for (const p of body) {
      if (!held.some(h => h.code === p.code)) held.push(row(`ct-${held.length + 1}`, p.name, p.code))
    }
  })
  toastInfo.mockReset()
  toastSuccess.mockReset()
  permissions.clear()
})

describe('CatalogueQuickAdd — who sees it', () => {
  it('says nothing matched, and offers no Add, to a caller who cannot manage catalogues', async () => {
    const w = await mountAdd()

    expect(w.text()).toContain('No campaign types found')
    expect(buttonBy(w, 'Add')).toBeUndefined()
  })

  it('offers Add to a catalogue manager', async () => {
    permissions.add('srm:catalogues.manage')
    const w = await mountAdd()

    expect(buttonBy(w, 'Add')).toBeDefined()
  })
})

describe('CatalogueQuickAdd — adding', () => {
  beforeEach(() => permissions.add('srm:catalogues.manage'))

  it('opens the catalogue dialog seeded with the field\'s search', async () => {
    const w = await mountAdd({ search: 'Zakat' })
    await pressAdd(w)

    expect((w.findAll('input')[0]!.element as HTMLInputElement).value).toBe('Zakat')
  })

  it('posts the rows, refreshes the directory and hands the field the new rows', async () => {
    const w = await mountAdd()
    const cat = useCataloguesStore()
    const ensure = vi.spyOn(cat, 'ensureLoaded').mockResolvedValue()

    await openAndSubmit(w, 'Zakat', 'zak')

    expect(postMock).toHaveBeenCalledWith(CATALOGUE_ROUTES.create('campaign-types'), [{ name: 'Zakat', code: 'ZAK' }])
    expect(ensure).toHaveBeenCalledWith(['campaignType'], { force: true })
    expect(created).toHaveLength(1)
    expect(created[0]!.map(r => [r.id, r.code])).toEqual([['ct-2', 'ZAK']])
    expect(toastSuccess).toHaveBeenCalled()
  })

  it('creates nothing and hands back nothing when the code is already held', async () => {
    const w = await mountAdd()

    await openAndSubmit(w, 'Ramadan appeal', 'RAM')

    expect(created).toEqual([])
    expect(toastInfo).toHaveBeenCalled()
  })
})
