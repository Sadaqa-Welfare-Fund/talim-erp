import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { RETIRED_SUFFIX, useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'

const ROUTE = '/api/srm/catalogues'

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
})

describe('useCataloguesStore.ensureLoaded', () => {
  it('requests only the given types via ?types= and populates them', async () => {
    getMock.mockResolvedValue({
      campaignType: [{ id: 'ct1', name: 'Ramadan' }],
      campaignStatus: [{ id: 'Active', name: 'Active' }],
    })
    const store = useCataloguesStore()
    await store.ensureLoaded(['campaignType', 'campaignStatus'])

    expect(getMock).toHaveBeenCalledOnce()
    expect(getMock).toHaveBeenCalledWith(ROUTE, { types: 'campaignType,campaignStatus' })
    expect(store.options('campaignType')).toHaveLength(1)
    expect(store.options('campaignStatus')).toHaveLength(1)
  })

  it('requests without a types param when no types are given, populating all', async () => {
    getMock.mockResolvedValue({
      country: [{ id: 'c1', name: 'Yemen' }],
      language: [{ id: 'l1', name: 'Arabic' }],
    })
    const store = useCataloguesStore()
    await store.ensureLoaded()

    expect(getMock).toHaveBeenCalledWith(ROUTE, undefined)
    expect(store.options('country')).toHaveLength(1)
    expect(store.options('language')).toHaveLength(1)
  })

  it('does not refetch an already-cached type', async () => {
    getMock.mockResolvedValue({ country: [{ id: 'c1', name: 'Yemen' }] })
    const store = useCataloguesStore()
    await store.ensureLoaded(['country'])
    await store.ensureLoaded(['country'])

    expect(getMock).toHaveBeenCalledOnce()
  })

  it('fetches only the missing types on a partially-cached request and merges', async () => {
    const store = useCataloguesStore()
    getMock.mockResolvedValueOnce({ country: [{ id: 'c1', name: 'Yemen' }] })
    await store.ensureLoaded(['country'])

    getMock.mockResolvedValueOnce({ language: [{ id: 'l1', name: 'Arabic' }] })
    await store.ensureLoaded(['country', 'language'])

    expect(getMock).toHaveBeenCalledTimes(2)
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, { types: 'language' })
    expect(store.options('country')).toHaveLength(1) // kept
    expect(store.options('language')).toHaveLength(1) // added
  })

  it('re-requests a cached type when force is set', async () => {
    getMock.mockResolvedValue({ partnerType: [{ id: 'p1', name: 'NGO' }] })
    const store = useCataloguesStore()
    await store.ensureLoaded(['partnerType'])
    await store.ensureLoaded(['partnerType'], { force: true })

    expect(getMock).toHaveBeenCalledTimes(2)
  })

  it('collapses concurrent requests for the same type into one HTTP call', async () => {
    let resolveFetch: (v: unknown) => void = () => {}
    getMock.mockReturnValue(new Promise((r) => { resolveFetch = r }))
    const store = useCataloguesStore()

    const p1 = store.ensureLoaded(['partnerType'])
    const p2 = store.ensureLoaded(['partnerType'])
    const p3 = store.ensureLoaded(['partnerType'])
    resolveFetch({ partnerType: [{ id: 'p1', name: 'NGO' }] })
    await Promise.all([p1, p2, p3])

    expect(getMock).toHaveBeenCalledOnce()
  })

  it('leaves catalogues empty (no throw) when the request fails', async () => {
    getMock.mockRejectedValue(new Error('boom'))
    const store = useCataloguesStore()
    await expect(store.ensureLoaded(['country'])).resolves.toBeUndefined()
    expect(store.options('country')).toEqual([])
  })
})

describe('useCataloguesStore.options / resolve', () => {
  it('options returns items for a loaded type and [] for an unloaded one', async () => {
    getMock.mockResolvedValue({ country: [{ id: 'c1', name: 'Yemen' }] })
    const store = useCataloguesStore()
    await store.ensureLoaded(['country'])

    expect(store.options('country')).toEqual([{ id: 'c1', name: 'Yemen' }])
    expect(store.options('language')).toEqual([])
  })

  it('resolve returns the name for a known id and the id unchanged for an unknown one', async () => {
    getMock.mockResolvedValue({ country: [{ id: 'c1', name: 'Yemen' }] })
    const store = useCataloguesStore()
    await store.ensureLoaded(['country'])

    expect(store.resolve('country', 'c1')).toBe('Yemen')
    expect(store.resolve('country', 'nope')).toBe('nope')
  })
})

describe('useCataloguesStore.optionsWith', () => {
  const LIVE = { id: 'dt1', name: 'Registration Certificate', code: null }
  const RETIRED = { id: 'dt-old', name: 'Insurance Certificate', code: null }

  async function loaded(rows = [LIVE]) {
    getMock.mockResolvedValue({ documentType: rows })
    const store = useCataloguesStore()
    await store.ensureLoaded(['documentType'])
    return store
  }

  it('appends a value the loaded directory does not offer, and marks it', async () => {
    const store = await loaded()

    const out = store.optionsWith('documentType', RETIRED)

    expect(out).toHaveLength(2)
    expect(out.at(-1)).toMatchObject({ id: 'dt-old' })
    expect(out.at(-1)!.name).toContain('Insurance Certificate')
    expect(out.at(-1)!.name).toContain(RETIRED_SUFFIX)
  })

  it('leaves a value the directory already offers alone', async () => {
    const store = await loaded()

    const out = store.optionsWith('documentType', LIVE)

    // No duplicate, and no marker on a row that is perfectly current.
    expect(out).toHaveLength(1)
    expect(out[0]!.name).toBe('Registration Certificate')
  })

  it('marks NOTHING while the catalogue is still unknown', async () => {
    const store = useCataloguesStore()

    // Never loaded: `map` has no key for the type. Deciding "absent" from the
    // empty list here would mark every stored value in the app as retired for
    // as long as the first request is in flight — on every form, every paint.
    const out = store.optionsWith('documentType', RETIRED)

    expect(out).toEqual([])
  })

  it('DOES reinstate once a catalogue has loaded and come back empty', async () => {
    const store = await loaded([])

    // Loaded and legitimately empty is not the same as unknown: the directory
    // answered, and it does not offer this value.
    const out = store.optionsWith('documentType', RETIRED)

    expect(out).toHaveLength(1)
    expect(out[0]!.name).toContain(RETIRED_SUFFIX)
  })

  it('takes a set and appends only the missing members', async () => {
    const store = await loaded()

    const out = store.optionsWith('documentType', [LIVE, RETIRED])

    // A retired member of a stored SET vanishes the same way as a single value
    // and is harder to notice — the next full-replace save would drop it.
    expect(out.map((o) => o.id)).toEqual(['dt1', 'dt-old'])
    expect(out.filter((o) => o.name.includes(RETIRED_SUFFIX))).toHaveLength(1)
  })

  it('equals the plain option list when the record holds nothing', async () => {
    const store = await loaded()

    for (const nothing of [null, undefined, []]) {
      expect(store.optionsWith('documentType', nothing)).toEqual(store.options('documentType'))
    }
  })

  it('keeps the identifier untouched, so the payload is unchanged', async () => {
    const store = await loaded()

    const out = store.optionsWith('documentType', RETIRED)

    // The marker is display only. What gets submitted is the id.
    expect(out.at(-1)!.id).toBe('dt-old')
  })
})

describe('useCataloguesStore.optionsForFilter', () => {
  const LIVE = { id: 't1', name: 'Donor', code: null }

  async function loaded() {
    getMock.mockResolvedValue({ tag: [LIVE] })
    const store = useCataloguesStore()
    await store.ensureLoaded(['tag'])
    return store
  }

  it('names a selected id the directory no longer offers from the rows on screen', async () => {
    // A filter holds ids only. A tag retired while selected, or arriving through a shared link, has no row in
    // the directory — so without this it renders with no label and cannot be deselected on its own.
    const store = await loaded()

    const out = store.optionsForFilter('tag', ['t1', 't-old'], [{ id: 't-old', name: 'Legacy' }])

    expect(out.map((o) => o.id)).toEqual(['t1', 't-old'])
    expect(out.at(-1)!.name).toBe(`Legacy ${RETIRED_SUFFIX}`)
  })

  it('still labels a selected id that nothing on screen can name', async () => {
    const store = await loaded()

    const out = store.optionsForFilter('tag', ['t-gone'], [])

    expect(out.at(-1)!.id).toBe('t-gone')
    expect(out.at(-1)!.name).toContain(RETIRED_SUFFIX)
    expect(out.at(-1)!.name).not.toContain('t-gone')
  })

  it('equals the plain option list when every selected id is offered', async () => {
    const store = await loaded()

    expect(store.optionsForFilter('tag', ['t1'], [])).toEqual(store.options('tag'))
    expect(store.optionsForFilter('tag', [], [])).toEqual(store.options('tag'))
  })
})
