import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, put: vi.fn() }))

import { useCatalogueAdminStore } from '~~/layers/catalogues/stores/useCatalogueAdminStore'
import { curatedByKey } from '~~/layers/catalogues/constants/catalogue-registry'
import { CITY_ROUTES } from '~~/layers/catalogues/constants/city-routes'

const KENYA = 'co-ke'

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  postMock.mockReset()
  getMock.mockResolvedValue([])
  postMock.mockResolvedValue(undefined)
})

describe('the parented catalogue', () => {
  it('is declared with its parent', () => {
    const city = curatedByKey('city')

    expect(city?.parent).toEqual({ key: 'country', label: 'Country' })
    // The eleven flat ones must not grow one by accident.
    expect(curatedByKey('country')?.parent).toBeUndefined()
  })

  it('issues no request until a parent is chosen', async () => {
    const store = useCatalogueAdminStore()

    await store.loadFor('city')

    // Not an empty catalogue and not a failure: the admin list answers 400
    // without its parent, so there is nothing legal to ask.
    expect(getMock).not.toHaveBeenCalled()
    expect(store.rows).toEqual([])
  })

  it('lists the chosen parent through the city route', async () => {
    const store = useCatalogueAdminStore()
    await store.loadFor('city')

    await store.setParent(KENYA)

    expect(getMock).toHaveBeenCalledTimes(1)
    expect(getMock.mock.calls[0]![0]).toBe(CITY_ROUTES.list(KENYA))
  })

  it('creates nested under the parent, not under the flat segment', async () => {
    const store = useCatalogueAdminStore()
    await store.loadFor('city')
    await store.setParent(KENYA)

    await store.create([{ name: 'Nairobi' }])

    // The country is a PATH segment on create and a QUERY parameter on the
    // list. Same catalogue, two shapes.
    expect(postMock.mock.calls[0]![0]).toBe(CITY_ROUTES.create(KENYA))
  })

  it('empties the table when the parent is cleared', async () => {
    getMock.mockResolvedValue([{ id: 'ci1', name: 'Nairobi', isActive: true }])
    const store = useCatalogueAdminStore()
    await store.loadFor('city')
    await store.setParent(KENYA)
    expect(store.rows).toHaveLength(1)

    await store.setParent(null)

    // Falling back to every city is the one thing this endpoint refuses.
    expect(store.rows).toEqual([])
  })

  it('still lists a flat catalogue through the generic route', async () => {
    const store = useCatalogueAdminStore()

    await store.loadFor('country')

    expect(getMock).toHaveBeenCalledTimes(1)
    expect(getMock.mock.calls[0]![0]).toBe('/api/srm/catalogues/countries')
  })
})
