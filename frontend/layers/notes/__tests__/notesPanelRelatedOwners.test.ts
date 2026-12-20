import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const delMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, del: delMock }))

import { useNotesPanelStore } from '~~/layers/notes/stores/useNotesPanelStore'

function page(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0, ...overrides }
}

function lastParams(): Record<string, unknown> {
  return getMock.mock.calls.at(-1)![1] as Record<string, unknown>
}

/**
 * Widening a panel's feed to related records the CALLER named.
 *
 * The property under test is that the store forwards what it was handed and
 * never goes looking: the endpoint ORs across the owner arrays it receives, and
 * `note-api` deliberately withholds that reach from the server, so a store that
 * discovered relationships would be inventing it.
 */
describe('useNotesPanelStore related owners', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    getMock.mockReset()
    postMock.mockReset()
    delMock.mockReset()
    getMock.mockResolvedValue(page())
    postMock.mockResolvedValue({ id: 'n1' })
    delMock.mockResolvedValue(undefined)
  })

  it('sends the owner and the related ids together', async () => {
    const notes = useNotesPanelStore()

    await notes.loadForOwner('partner', 'p1', { contact: ['c1', 'c2'] })

    expect(lastParams().partnerIds).toEqual(['p1'])
    expect(lastParams().contactIds).toEqual(['c1', 'c2'])
  })

  /** The four other detail pages' behaviour, unchanged. */
  it('sends the owner alone when no related records were supplied', async () => {
    const notes = useNotesPanelStore()

    await notes.loadForOwner('campaign', 'ca1')

    expect(lastParams().campaignIds).toEqual(['ca1'])
    expect(lastParams()).not.toHaveProperty('contactIds')
    expect(lastParams()).not.toHaveProperty('partnerIds')
  })

  /** A partner with no contacts must not send an empty array — the panel would
   *  then be asking for "notes owned by no contact", which is not a question. */
  it('omits an empty related list rather than sending it', async () => {
    const notes = useNotesPanelStore()

    await notes.loadForOwner('partner', 'p1', { contact: [] })

    expect(lastParams().partnerIds).toEqual(['p1'])
    expect(lastParams()).not.toHaveProperty('contactIds')
  })

  /**
   * The leak this store's rebuild-don't-mutate rule exists to stop, now with a
   * second way to leak: one partner's contact ids following the reader to the
   * next partner would show notes belonging to somebody else's contacts.
   */
  it('rebuilds the query so a previous partner\'s contacts cannot survive', async () => {
    const notes = useNotesPanelStore()

    await notes.loadForOwner('partner', 'p1', { contact: ['c1', 'c2'] })
    await notes.loadForOwner('partner', 'p2', { contact: ['c9'] })

    expect(lastParams().partnerIds).toEqual(['p2'])
    expect(lastParams().contactIds).toEqual(['c9'])
  })

  it('drops the related ids entirely when the next record has none', async () => {
    const notes = useNotesPanelStore()

    await notes.loadForOwner('partner', 'p1', { contact: ['c1'] })
    await notes.loadForOwner('partner', 'p2')

    expect(lastParams().partnerIds).toEqual(['p2'])
    expect(lastParams()).not.toHaveProperty('contactIds')
  })

  it('carries every related id, however many there are', async () => {
    const notes = useNotesPanelStore()
    const ids = Array.from({ length: 120 }, (_, i) => `c${i}`)

    await notes.loadForOwner('partner', 'p1', { contact: ids })

    expect(lastParams().contactIds).toHaveLength(120)
    expect(lastParams().contactIds).toEqual(ids)
  })

  /** Merged, not overwritten — otherwise naming related records of the owner's
   *  own kind would silently replace the owner's filter. */
  it('merges related ids of the same kind as the owner', async () => {
    const notes = useNotesPanelStore()

    await notes.loadForOwner('partner', 'p1', { partner: ['p2', 'p3'] })

    expect(lastParams().partnerIds).toEqual(['p1', 'p2', 'p3'])
  })

  // ── The widening survives a write ─────────────────────────────────────────

  /**
   * A reload that forgot the related ids would narrow the feed back to the owner
   * alone. The notes would still exist; they would just stop being shown, right
   * after the reader wrote one — which reads as the write having removed them.
   */
  it('keeps the widening after creating a note', async () => {
    const notes = useNotesPanelStore()
    await notes.loadForOwner('partner', 'p1', { contact: ['c1'] })

    await notes.create('A new note')

    expect(lastParams().partnerIds).toEqual(['p1'])
    expect(lastParams().contactIds).toEqual(['c1'])
  })

  it('keeps the widening after retracting a note', async () => {
    const notes = useNotesPanelStore()
    await notes.loadForOwner('partner', 'p1', { contact: ['c1'] })

    await notes.retract('n1')

    expect(lastParams().partnerIds).toEqual(['p1'])
    expect(lastParams().contactIds).toEqual(['c1'])
  })

  /**
   * Reading widens; writing does not. The create payload names the panel's own
   * owner and never a related record — a note about a contact is written from
   * that contact's page.
   */
  it('writes to the owner, never to a related record', async () => {
    const notes = useNotesPanelStore()
    await notes.loadForOwner('partner', 'p1', { contact: ['c1', 'c2'] })

    await notes.create('A new note')

    const body = postMock.mock.calls.at(-1)![1] as Record<string, unknown>
    expect(body.partnerId).toBe('p1')
    expect(body.contactId).toBeNull()
  })
})
