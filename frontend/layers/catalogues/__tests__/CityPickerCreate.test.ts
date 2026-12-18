// @vitest-environment nuxt
/**
 * Change 4 of the inline catalogue create (2026-11-30): a catalogue manager creates a missing city of the chosen
 * country from the CityPicker itself. The flow is `useInlineCreate`'s (covered through `useInlineCatalogueCreate.test.ts`);
 * this pins what is particular to city — the per-country routes, the country as a precondition, a country change
 * mid-create, and a held city that must not read "(retired)" before the country's list has arrived.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { nextTick } from 'vue'

// See cityPair.test.ts: only lets the picker mount.
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const confirmMock = vi.hoisted(() => vi.fn())
const toastInfo = vi.hoisted(() => vi.fn())
const permissions = vi.hoisted(() => new Set<string>())
mockNuxtImport('useApi', () => () => ({ get: getMock, put: putMock, post: postMock, del: vi.fn() }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: (key: string) => permissions.has(key) }))
mockNuxtImport('useAppConfirm', () => () => ({ require: confirmMock }))
mockNuxtImport('useAppToast', () => () => ({ info: toastInfo, success: vi.fn(), error: vi.fn(), warn: vi.fn() }))

import CityPicker from '~~/layers/catalogues/components/CityPicker.vue'
import { CITY_ROUTES } from '~~/layers/catalogues/constants/city-routes'

const KENYA = 'co-ke'
const TANZANIA = 'co-tz'
const NAIROBI = { id: 'ci-nbo', name: 'Nairobi', code: null }
const KISUMU = { id: 'ci-ksm', name: 'Kisumu', code: null }

/** The country's active cities, as the server holds them; a POST adds to it. */
let kenya: { id: string, name: string, code: null }[] = []

function mountPicker(props: Record<string, unknown> = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  return mountSuspended(CityPicker, {
    props: { countryId: KENYA, ...props },
    global: { plugins: [pinia] },
  })
}

type Wrapper = Awaited<ReturnType<typeof mountPicker>>
const menu = (w: Wrapper) => w.findComponent({ name: 'UInputMenu' })

async function typeIn(w: Wrapper, term: string) {
  menu(w).vm.$emit('update:searchTerm', term)
  await nextTick()
}

async function createFrom(w: Wrapper, term: string) {
  menu(w).vm.$emit('create', term)
  await flushPromises()
}

beforeEach(() => {
  kenya = [NAIROBI]
  permissions.clear()
  permissions.add('srm:catalogues.manage')
  permissions.add('srm:catalogues.read')
  getMock.mockReset().mockImplementation(async (url: string) => {
    if (url === CITY_ROUTES.byCountry(KENYA)) return [...kenya]
    if (url === CITY_ROUTES.list(KENYA)) return kenya.map(c => ({ ...c, isActive: true }))
    return []
  })
  postMock.mockReset().mockImplementation(async (_url: string, body: { name: string }[]) => {
    for (const { name } of body) kenya.push({ id: `ci-${name.toLowerCase()}`, name, code: null })
  })
  putMock.mockReset()
  confirmMock.mockReset()
  toastInfo.mockReset()
})

describe('CityPicker — the create item', () => {
  it('is offered at the bottom for a name the country lacks', async () => {
    const wrapper = await mountPicker()
    await flushPromises()
    await typeIn(wrapper, 'Kis')

    expect(menu(wrapper).props('createItem')).toEqual({ when: 'always', position: 'bottom' })
  })

  it('is not offered for a city the country already has', async () => {
    const wrapper = await mountPicker()
    await flushPromises()
    await typeIn(wrapper, '  nairobi ')

    expect(menu(wrapper).props('createItem')).toBe(false)
  })

  it('is not offered without the catalogue manage permission', async () => {
    permissions.delete('srm:catalogues.manage')
    const wrapper = await mountPicker()
    await flushPromises()
    await typeIn(wrapper, 'Kisumu')

    expect(menu(wrapper).props('createItem')).toBe(false)
  })

  it('is not offered before a country is chosen — a city has no meaning without one', async () => {
    const wrapper = await mountPicker({ countryId: null })
    await flushPromises()
    await typeIn(wrapper, 'Kisumu')

    expect(menu(wrapper).props('createItem')).toBe(false)
  })
})

describe('CityPicker — creating a city', () => {
  it('posts the canonical name under the chosen country and selects the new city', async () => {
    const wrapper = await mountPicker()
    await flushPromises()
    await typeIn(wrapper, '  Kisumu ')

    await createFrom(wrapper, '  Kisumu ')

    expect(postMock).toHaveBeenCalledWith(CITY_ROUTES.create(KENYA), [{ name: 'Kisumu' }], expect.anything())
    expect(wrapper.emitted('update:cityId')?.at(-1)).toEqual(['ci-kisumu'])
  })

  it('offers the new city once it is created', async () => {
    const wrapper = await mountPicker()
    await flushPromises()

    await createFrom(wrapper, 'Kisumu')

    const ids = (menu(wrapper).props('items') as { id: string }[]).map(c => c.id)
    expect(ids).toContain('ci-kisumu')
  })

  it('selects a city the country already has instead of posting it', async () => {
    const wrapper = await mountPicker()
    await flushPromises()

    await createFrom(wrapper, 'NAIROBI')

    expect(postMock).not.toHaveBeenCalled()
    expect(wrapper.emitted('update:cityId')?.at(-1)).toEqual([NAIROBI.id])
  })

  it('asks before restoring a retired city of that name, then selects it', async () => {
    const retired = { ...KISUMU, isActive: false, description: undefined }
    postMock.mockImplementation(async () => {}) // skipped: the name is held by a retired row
    getMock.mockImplementation(async (url: string) => {
      if (url === CITY_ROUTES.byCountry(KENYA)) return [...kenya]
      if (url === CITY_ROUTES.list(KENYA)) return [{ ...NAIROBI, isActive: true }, retired]
      return []
    })
    putMock.mockImplementation(async () => { kenya.push(KISUMU) })
    confirmMock.mockImplementation((opts: { accept: () => void }) => opts.accept())
    const wrapper = await mountPicker()
    await flushPromises()

    await createFrom(wrapper, 'Kisumu')

    expect(confirmMock).toHaveBeenCalledTimes(1)
    expect(putMock).toHaveBeenCalledWith(CITY_ROUTES.update(KISUMU.id), { name: 'Kisumu', isActive: true }, expect.anything())
    expect(wrapper.emitted('update:cityId')?.at(-1)).toEqual([KISUMU.id])
  })

  it('does not select the new city when the country changed while it was created', async () => {
    let release!: () => void
    postMock.mockImplementation(() => new Promise<void>((r) => { release = r }))
    const wrapper = await mountPicker({ cityId: NAIROBI.id })
    await flushPromises()

    menu(wrapper).vm.$emit('create', 'Kisumu')
    await nextTick()
    await wrapper.setProps({ countryId: TANZANIA })
    release()
    await flushPromises()

    // It belongs to Kenya; selected under Tanzania it would be refused with a 400 naming the city field.
    expect(wrapper.emitted('update:cityId')?.at(-1)).toEqual([null])
    // Nor is Kenya's list reloaded under Tanzania: only the read at mount.
    expect(getMock.mock.calls.filter(c => c[0] === CITY_ROUTES.byCountry(KENYA))).toHaveLength(1)
  })

  it('reports a failed create under the field, tied to the control', async () => {
    postMock.mockRejectedValue(Object.assign(new Error('boom'), { statusCode: 500 }))
    const wrapper = await mountPicker({ id: 'contact-city' })
    await flushPromises()

    await createFrom(wrapper, 'Kisumu')

    const alert = wrapper.get('[role="alert"]')
    expect(alert.text()).toContain('Could not create the city "Kisumu"')
    expect(wrapper.get('input#contact-city').attributes('aria-describedby')).toBe(alert.attributes('id'))
  })
})

describe('CityPicker — a held city before the list arrives', () => {
  it('is named plainly until the country\'s list has come back without it', async () => {
    let release!: (rows: unknown[]) => void
    getMock.mockImplementation(() => new Promise((r) => { release = r }))
    const held = { id: 'ci-old', name: 'Old Town', code: null }
    const wrapper = await mountPicker({ initial: held, cityId: held.id })

    // The input menu writes the label into its text when the value is set and does not rewrite it when the list
    // lands, so a premature "(retired)" would stay on an active city for good.
    const before = menu(wrapper).props('items') as { id: string, name: string }[]
    expect(before.find(c => c.id === held.id)!.name).toBe('Old Town')

    release([NAIROBI])
    await flushPromises()
    const after = menu(wrapper).props('items') as { id: string, name: string }[]
    expect(after.find(c => c.id === held.id)!.name).toContain('retired')
  })
})
