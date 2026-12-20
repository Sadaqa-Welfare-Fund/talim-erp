import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { effectScope, nextTick, reactive } from 'vue'

const postMock = vi.hoisted(() => vi.fn())
const route = vi.hoisted(() => ({ value: null as null | { query: Record<string, unknown> } }))
const replaceMock = vi.hoisted(() => vi.fn())

mockNuxtImport('useApi', () => () => ({ post: postMock }))
mockNuxtImport('useRoute', () => () => route.value)
mockNuxtImport('useRouter', () => () => ({ replace: replaceMock }))

import { useSearchUrlSync } from '../composables/useSearchUrlSync'
import { useSearchStore } from '../stores/useSearchStore'

const EMPTY = { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0, facets: { types: [], tags: [], countries: [], responsible: [] }, ignoredTypes: [] }

function start(query: Record<string, unknown>) {
  route.value = reactive({ query })
  const scope = effectScope()
  const sync = scope.run(() => useSearchUrlSync())!
  return { sync, scope }
}

beforeEach(() => {
  setActivePinia(createPinia())
  postMock.mockReset().mockResolvedValue(EMPTY)
  replaceMock.mockReset().mockImplementation((loc: { query: Record<string, unknown> }) => {
    route.value!.query = loc.query
    return Promise.resolve()
  })
})

describe('useSearchUrlSync', () => {
  it('loads the state the URL holds and asks once', async () => {
    const { sync } = start({ q: 'water', types: 'Projects', page: '2' })
    await sync.load()
    const store = useSearchStore()
    expect(store.q).toBe('water')
    expect(store.types).toEqual(['Projects'])
    expect(postMock).toHaveBeenCalledTimes(1)
    expect(postMock.mock.calls[0]![1]).toMatchObject({ q: 'water', types: ['Projects'], pageNumber: 2 })
  })

  it('writes each request\'s state to the address bar, replacing the entry', async () => {
    const { sync } = start({})
    await sync.load()
    const store = useSearchStore()
    store.q = 'water'
    await store.applyFilters()
    await nextTick()
    expect(replaceMock).toHaveBeenLastCalledWith({ query: { q: 'water' } })
  })

  it('follows a navigation to a different /search URL (the palette while on the page)', async () => {
    const { sync } = start({ q: 'water' })
    await sync.load()
    postMock.mockClear()
    route.value!.query = { q: 'tanks', types: 'Projects' }
    await nextTick()
    await nextTick()
    const store = useSearchStore()
    expect(store.q).toBe('tanks')
    expect(postMock).toHaveBeenCalledTimes(1)
  })

  it('does not ask again when the URL change is its own', async () => {
    const { sync } = start({})
    await sync.load()
    postMock.mockClear()
    const store = useSearchStore()
    store.q = 'water'
    await store.applyFilters()
    await nextTick()
    await nextTick()
    expect(postMock).toHaveBeenCalledTimes(1)
  })
})
