import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, put: putMock, post: postMock }))

import { useProjectStore } from '~~/layers/projects/stores/useProjectStore'

const CITY = { id: 'ci-nbo', name: 'Nairobi', code: null }

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  putMock.mockReset()
  putMock.mockResolvedValue({ id: 'pr1' })
})

describe('a project keeps its city through an edit', () => {
  it('sends cityId on update', async () => {
    const store = useProjectStore()

    await store.update('pr1', {
      title: 'Winter appeal',
      partnerId: 'p1',
      startDate: '2026-01-01',
      endDate: '2026-03-01',
      isOngoing: false,
      priority: 'Medium',
      cityId: CITY.id,
      description: null,
      managerUserId: null,
      targetQty: null,
      beneficiaryCount: null,
      tagIds: [],
    })

    // THE SILENT-LOSS REGRESSION. `PUT` is a full replace, so omitting `cityId`
    // CLEARS it — and the form did not send it because the form did not know
    // the field existed. Every edit erased the city with no error, on a field
    // the screen never showed. A 400 is a bug report; this was not.
    const body = putMock.mock.calls[0]![1] as Record<string, unknown>
    expect(body.cityId).toBe(CITY.id)
  })

  it('sends no region', async () => {
    const store = useProjectStore()

    await store.update('pr1', {
      title: 'Winter appeal',
      partnerId: 'p1',
      startDate: '2026-01-01',
      endDate: null,
      isOngoing: true,
      priority: 'Medium',
      cityId: null,
      description: null,
      managerUserId: null,
      targetQty: null,
      beneficiaryCount: null,
      tagIds: [],
    })

    // "There is no free-text region field anymore." It was a REQUIRED input in
    // both forms whose value the server discarded as an unknown property.
    expect(putMock.mock.calls[0]![1]).not.toHaveProperty('region')
  })
})
