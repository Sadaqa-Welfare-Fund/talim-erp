import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useSearchFieldsStore } from '../stores/useSearchFieldsStore'
import { SEARCH_ROUTES } from '../constants/search-routes'
import { FIELDS } from './fixtures/search-fields'

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset().mockResolvedValue(FIELDS)
})

describe('useSearchFieldsStore', () => {
  it('asks once, however many callers want it', async () => {
    const s = useSearchFieldsStore()
    await Promise.all([s.ensureLoaded(), s.ensureLoaded()])
    await s.ensureLoaded()
    expect(getMock).toHaveBeenCalledTimes(1)
    expect(getMock).toHaveBeenCalledWith(SEARCH_ROUTES.fields)
    expect(s.fields.map(f => f.name)).toContain('tag')
    expect(s.field('due')?.operators).toEqual(['between', 'before', 'after'])
  })

  it('marks a failure and asks again next time', async () => {
    getMock.mockRejectedValueOnce(new Error('boom'))
    const s = useSearchFieldsStore()
    await s.ensureLoaded()
    expect(s.failed).toBe(true)
    expect(s.loaded).toBe(false)
    await s.ensureLoaded()
    expect(getMock).toHaveBeenCalledTimes(2)
    expect(s.loaded).toBe(true)
  })
})
