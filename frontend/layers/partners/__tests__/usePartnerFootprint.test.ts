// @vitest-environment nuxt
/**
 * usePartnerFootprint — the Overview's counts and recent projects, read off the
 * existing paged lists (`totalCount` with `pageSize=1`). Each module is asked
 * only when the caller may read it; a figure the caller may not see is `null`,
 * never requested — so no 403 and no toast.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { defineComponent, h, ref, type Ref } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { usePartnerFootprint, type FootprintGates } from '~~/layers/partners/composables/usePartnerFootprint'

const page = (totalCount: number, items: unknown[] = []) => ({ items, page: 1, pageSize: 1, totalCount, totalPages: 1 })
const ALL: FootprintGates = { projects: true, contacts: true, tasks: true }

const PROJECT = { id: 'pr1', code: 'PR-001', title: 'Clean Water', status: { id: 'Draft', name: 'Draft' } }

function answer(url: string, params: Record<string, unknown>) {
  if (url === '/api/projects' && params.status === 'Completed') return Promise.resolve(page(4))
  if (url === '/api/projects') return Promise.resolve(page(7, [PROJECT]))
  if (url === '/api/contacts') return Promise.resolve(page(3))
  if (url === '/api/tasks') return Promise.resolve(page(2))
  return Promise.reject(new Error(`unexpected ${url}`))
}

async function host(id: Ref<string>, gates: FootprintGates = ALL) {
  let footprint!: ReturnType<typeof usePartnerFootprint>
  const Host = defineComponent({
    setup() {
      footprint = usePartnerFootprint(id, () => gates)
      return () => h('div')
    },
  })
  await mountSuspended(Host)
  return () => footprint
}

beforeEach(() => {
  getMock.mockReset()
  getMock.mockImplementation(answer)
})

describe('usePartnerFootprint', () => {
  it('asks each list for its total with the documented filters', async () => {
    await host(ref('p1'))
    await flushPromises()

    const calls = getMock.mock.calls.map(([url, params]) => [url, params])
    expect(calls).toContainEqual(['/api/projects', { partnerIds: ['p1'], status: 'Completed', pageNumber: 1, pageSize: 1 }])
    expect(calls).toContainEqual(['/api/contacts', { partnerId: 'p1', isActive: true, pageNumber: 1, pageSize: 1 }])
    expect(calls).toContainEqual(['/api/tasks', { partnerIds: ['p1'], liveOnly: true, pageNumber: 1, pageSize: 1 }])
    expect(calls).toContainEqual(['/api/projects', { partnerIds: ['p1'], pageNumber: 1, pageSize: 3 }])
    expect(getMock).toHaveBeenCalledTimes(4)
  })

  it('keeps a 403 on the page and out of the toast', async () => {
    await host(ref('p1'))
    await flushPromises()

    for (const call of getMock.mock.calls)
      expect(call[2]).toEqual({ forbidden: 'soft', toast: false })
  })

  it('reads the totals and the recent rows', async () => {
    const fp = await host(ref('p1'))
    await flushPromises()

    expect(fp().delivered).toEqual({ status: 'ready', count: 4 })
    expect(fp().contacts).toEqual({ status: 'ready', count: 3 })
    expect(fp().openTasks).toEqual({ status: 'ready', count: 2 })
    expect(fp().recent).toEqual({ status: 'ready', items: [PROJECT], total: 7 })
  })

  it('is loading — not zero — until the answer arrives', async () => {
    getMock.mockImplementation(() => new Promise(() => {}))
    const fp = await host(ref('p1'))

    expect(fp().delivered).toEqual({ status: 'loading' })
    expect(fp().contacts).toEqual({ status: 'loading' })
    expect(fp().openTasks).toEqual({ status: 'loading' })
    expect(fp().recent).toEqual({ status: 'loading' })
  })

  it('marks one failed figure without touching the others', async () => {
    getMock.mockImplementation((url: string, params: Record<string, unknown>) =>
      url === '/api/contacts' ? Promise.reject(new Error('500')) : answer(url, params))
    const fp = await host(ref('p1'))
    await flushPromises()

    expect(fp().contacts).toEqual({ status: 'failed' })
    expect(fp().delivered).toEqual({ status: 'ready', count: 4 })
  })

  it('neither requests nor holds a figure the caller may not read', async () => {
    const fp = await host(ref('p1'), { projects: false, contacts: true, tasks: false })
    await flushPromises()

    expect(getMock.mock.calls.map(([url]) => url)).toEqual(['/api/contacts'])
    expect(fp().delivered).toBeNull()
    expect(fp().recent).toBeNull()
    expect(fp().openTasks).toBeNull()
    expect(fp().contacts).toEqual({ status: 'ready', count: 3 })
  })

  it('refetches when the partner changes, and a late answer for the old one is dropped', async () => {
    const resolvers: Array<() => void> = []
    getMock.mockImplementation((url: string, params: Record<string, unknown>) =>
      new Promise((resolve) => { resolvers.push(() => resolve(answer(url, params))) }))
    const id = ref('p1')
    const fp = await host(id)
    const first = resolvers.splice(0)

    id.value = 'p2'
    await flushPromises()
    expect(getMock.mock.calls.filter(([, p]) => (p.partnerIds?.[0] ?? p.partnerId) === 'p2')).toHaveLength(4)
    expect(fp().contacts).toEqual({ status: 'loading' })

    // The p1 answers land after the switch: they must not paint p2's figures.
    first.forEach((r) => r())
    await flushPromises()
    expect(fp().contacts).toEqual({ status: 'loading' })

    resolvers.forEach((r) => r())
    await flushPromises()
    expect(fp().contacts).toEqual({ status: 'ready', count: 3 })
  })
})
