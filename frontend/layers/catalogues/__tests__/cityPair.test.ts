// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()`, which never settles in the
// nuxt environment (see UserMenu.test.ts). CityPicker has nothing to do with
// auth; this only lets it mount.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

const getMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, put: putMock, post: postMock, del: vi.fn() }))

import CityPicker from '~~/layers/catalogues/components/CityPicker.vue'
import { CITY_ROUTES } from '~~/layers/catalogues/constants/city-routes'

const KENYA = 'co-ke'
const NAIROBI = { id: 'ci-nbo', name: 'Nairobi', code: null }
const MOMBASA = { id: 'ci-mba', name: 'Mombasa', code: null }

function mountPicker(props: Record<string, unknown> = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  return mountSuspended(CityPicker, {
    props: { countryId: KENYA, ...props },
    global: { plugins: [pinia] },
  })
}

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue([NAIROBI, MOMBASA])
})

describe('CityPicker', () => {
  it('asks the chosen country for its cities, not a global list', async () => {
    await mountPicker()
    await flushPromises()

    // Cities scale with their parents, which is why even the admin list refuses
    // to run without a country. Fetching everything and narrowing here would
    // work in a demo and fail on a real catalogue.
    expect(getMock).toHaveBeenCalledTimes(1)
    expect(getMock.mock.calls[0]![0]).toBe(CITY_ROUTES.byCountry(KENYA))
  })

  it('offers nothing and asks for a country first when none is chosen', async () => {
    const wrapper = await mountPicker({ countryId: null })
    await flushPromises()

    expect(getMock).not.toHaveBeenCalled()
    expect(wrapper.text()).toContain('Pick the country first')
    expect(wrapper.findComponent({ name: 'UInputMenu' }).props('disabled')).toBe(true)
  })

  it('clears the chosen city when the country changes', async () => {
    const wrapper = await mountPicker({ cityId: NAIROBI.id })
    await flushPromises()

    await wrapper.setProps({ countryId: 'co-tz' })
    await flushPromises()

    // A city of the previous country is refused with a 400 naming the city
    // field, so leaving it selected yields a form that looks complete, cannot
    // be submitted, and blames a field the user never touched.
    expect(wrapper.emitted('update:cityId')?.at(-1)).toEqual([null])
  })

  it('keeps a held city the active list no longer carries, marked retired', async () => {
    const retired = { id: 'ci-old', name: 'Old Town', code: null }
    getMock.mockResolvedValue([NAIROBI])

    const wrapper = await mountPicker({ initial: retired, cityId: retired.id })
    await flushPromises()

    // Dropping it would silently clear a location the user never edited, on a
    // form they opened to change something else.
    const options = wrapper.findComponent({ name: 'UInputMenu' }).props('items') as { id: string, name: string }[]
    expect(options.map((o) => o.id)).toContain(retired.id)
    expect(options.find((o) => o.id === retired.id)!.name).toContain('retired')
  })

  it('says a country has no cities rather than reporting an error', async () => {
    getMock.mockResolvedValue([])

    const wrapper = await mountPicker()
    await flushPromises()

    // An unknown country answers `200 []`, so empty is a fact about the
    // catalogue and never a failure.
    expect(wrapper.text()).toContain('No cities recorded')
  })
})
