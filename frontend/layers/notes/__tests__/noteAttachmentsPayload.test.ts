/**
 * A note write carries the ids of its attached documents, in the order the caller listed them. Both stores build
 * the payload; an unattached note sends no `documentIds` key, exactly as an untagged note sends no `tagIds`.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())

mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, del: vi.fn() }))
mockNuxtImport('useAppToast', () => () => ({ success: vi.fn(), error: vi.fn() }))

import { useNotesListStore } from '~~/layers/notes/stores/useNotesListStore'
import { useNotesPanelStore } from '~~/layers/notes/stores/useNotesPanelStore'

const lastBody = () => postMock.mock.calls.at(-1)![1] as Record<string, unknown>

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
  postMock.mockReset()
  postMock.mockResolvedValue({ id: 'n1' })
})

describe('a note write carries its documents', () => {
  it('the list store sends documentIds in the order given', async () => {
    await useNotesListStore().create('Kickoff', { kind: 'partner', id: 'p1' }, { documentIds: ['d-2', 'd-1'] })
    expect(lastBody().documentIds).toEqual(['d-2', 'd-1'])
  })

  it('the panel store sends documentIds in the order given', async () => {
    const panel = useNotesPanelStore()
    await panel.loadForOwner('partner', 'p1')
    await panel.create('Kickoff', { documentIds: ['d-1'] })
    expect(lastBody().documentIds).toEqual(['d-1'])
  })

  it('sends no documentIds key when nothing is attached, from either store', async () => {
    await useNotesListStore().create('Kickoff', { kind: 'partner', id: 'p1' }, { documentIds: [] })
    expect(lastBody()).not.toHaveProperty('documentIds')

    const panel = useNotesPanelStore()
    await panel.loadForOwner('partner', 'p1')
    await panel.create('Kickoff')
    expect(lastBody()).not.toHaveProperty('documentIds')
  })

  it('copies the ids rather than sending the caller array', async () => {
    const ids = ['d-1']
    await useNotesListStore().create('Kickoff', { kind: 'partner', id: 'p1' }, { documentIds: ids })
    expect(lastBody().documentIds).not.toBe(ids)
  })
})
