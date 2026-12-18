import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const delMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, del: delMock }))

import { useNotesPanelStore } from '~~/layers/notes/stores/useNotesPanelStore'
import type { Note, NoteOwnerKind } from '~~/layers/notes/types/note'

const ROUTE = '/api/notes'
const ME = 'u-me'

function page(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0, ...overrides }
}
function note(id: string, authorId = ME): Partial<Note> {
  return {
    id,
    body: 'Partner confirmed the extension',
    author: { id: authorId, name: 'Felipe A' },
    createdOnUtc: '2026-07-29T14:22:10.482Z',
  }
}
function lastParams(): Record<string, unknown> {
  return getMock.mock.calls.at(-1)![1] as Record<string, unknown>
}
function lastBody(): Record<string, unknown> {
  return postMock.mock.calls.at(-1)![1] as Record<string, unknown>
}

const KINDS: { kind: NoteOwnerKind, param: string }[] = [
  { kind: 'partner', param: 'partnerIds' },
  { kind: 'campaign', param: 'campaignIds' },
  { kind: 'project', param: 'projectIds' },
  { kind: 'contact', param: 'contactIds' },
  { kind: 'task', param: 'taskIds' },
]

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  postMock.mockReset()
  delMock.mockReset()
  getMock.mockResolvedValue(page())
  postMock.mockResolvedValue(note('n1'))
  delMock.mockResolvedValue(undefined)
})

describe('useNotesPanelStore.loadForOwner', () => {
  it.each(KINDS)('scopes by $kind alone', async ({ kind, param }) => {
    const store = useNotesPanelStore()

    await store.loadForOwner(kind, 'o1')

    expect(getMock).toHaveBeenCalledWith(ROUTE, { [param]: ['o1'], pageNumber: 1, pageSize: 5 })
  })

  it('never sends two owner filters, for any kind', async () => {
    const store = useNotesPanelStore()
    for (const { kind, param } of KINDS) {
      await store.loadForOwner(kind, 'o1')
      const owners = ['partnerIds', 'campaignIds', 'projectIds', 'contactIds', 'taskIds']
        .filter((k) => k in lastParams())
      expect(owners).toEqual([param])
    }
  })

  it('leaves no previous owner filter after cycling every kind', async () => {
    // The query is REBUILT from `emptyQuery()` rather than mutated. Mutating
    // would leave all five owner filters stacked by the end of this, and the
    // feed would silently return nothing.
    const store = useNotesPanelStore()
    for (const { kind } of KINDS) await store.loadForOwner(kind, 'o1')

    // `task` is last in KINDS, so it is the one that should survive.
    expect(lastParams()).toEqual({ taskIds: ['o1'], pageNumber: 1, pageSize: 5 })
  })

  it('adopts the returned page and clears held items first', async () => {
    getMock.mockResolvedValue(page({ items: [note('a')], totalCount: 1, totalPages: 1 }))
    const store = useNotesPanelStore()

    await store.loadForOwner('project', 'p1')

    expect(store.items).toHaveLength(1)
    expect(store.totalCount).toBe(1)
    expect(store.loading).toBe(false)
  })

  it('sends no filter the panel does not expose', async () => {
    // `search`, `authorUserIds` and the date window are modelled but unexposed.
    // Nothing should reach the wire that no control can set.
    const store = useNotesPanelStore()
    await store.loadForOwner('partner', 'pt1')

    for (const k of ['search', 'authorUserIds', 'createdFrom', 'createdTo']) {
      expect(lastParams()).not.toHaveProperty(k)
    }
  })
})

describe('useNotesPanelStore.setPage', () => {
  it('translates zero-based to one-based and keeps the owner', async () => {
    const store = useNotesPanelStore()
    await store.loadForOwner('campaign', 'c1')

    await store.setPage({ page: 2 })

    expect(lastParams()).toMatchObject({ campaignIds: ['c1'], pageNumber: 3, pageSize: 5 })
  })

  it('ignores any rows value in the event', async () => {
    // `setPage` never reads `rows` — that omission is what makes an arbitrary
    // page size unreachable from the UI.
    const store = useNotesPanelStore()
    await store.loadForOwner('campaign', 'c1')

    await store.setPage({ page: 1, rows: 999 } as { page: number })

    expect(lastParams()).toMatchObject({ pageSize: 5 })
  })
})

describe('useNotesPanelStore.create', () => {
  it('sends the body and exactly one owner, and NO author', async () => {
    const store = useNotesPanelStore()
    await store.loadForOwner('project', 'p1')

    await store.create('Partner confirmed the extension')

    expect(postMock).toHaveBeenCalledWith(ROUTE, {
      body: 'Partner confirmed the extension',
      partnerId: null,
      campaignId: null,
      projectId: 'p1',
      contactId: null,
      taskId: null,
      // Sent explicitly rather than omitted. The server defaults it to false, so
      // both spellings mean the same thing — but this one is READ, unlike the
      // `authorUserId` the comment below is about, so stating it is not a claim
      // the server ignores.
      isIncident: false,
    })
    // `followUp` is ABSENT, not null or empty: the endpoint reads presence, and
    // `followUp: {}` is a 400 rather than "no follow-up wanted".
    expect(lastBody()).not.toHaveProperty('followUp')
    const owners = ['partnerId', 'campaignId', 'projectId', 'contactId', 'taskId']
      .filter((k) => lastBody()[k] !== null)
    expect(owners).toEqual(['projectId'])

    // ABSENT, not merely unused. The server takes the author from the token and
    // ignores an extra key, so a reintroduced `authorUserId` would keep every
    // other assertion green while quietly claiming to name the writer.
    expect(lastBody()).not.toHaveProperty('authorUserId')
  })

  it('sends taskId alone when the owner is a task', async () => {
    // The fifth owner, and the only one that itself has an owner
    // (note → task → project → partner).
    const store = useNotesPanelStore()
    await store.loadForOwner('task', 't1')

    await store.create('Called, no answer — retrying Thursday')

    const body = lastBody()
    expect(body.taskId).toBe('t1')
    for (const k of ['partnerId', 'campaignId', 'projectId', 'contactId']) {
      expect(body[k]).toBeNull()
    }
  })

  it('trims the body', async () => {
    const store = useNotesPanelStore()
    await store.loadForOwner('partner', 'pt1')

    await store.create('   spaced out   ')

    expect(lastBody().body).toBe('spaced out')
  })

  it('reloads the first page so the new note lands at its top', async () => {
    // The feed is createdOnUtc DESC, so a reload puts the new note where it
    // belongs — and keeps totalCount and the paginator honest, which a local
    // insert would not.
    const store = useNotesPanelStore()
    await store.loadForOwner('contact', 'ct1')
    await store.setPage({ page: 2 })

    await store.create('a note')

    expect(lastParams()).toMatchObject({ contactIds: ['ct1'], pageNumber: 1 })
  })

  it('reports failure without reloading, so the composer can keep its draft', async () => {
    const store = useNotesPanelStore()
    await store.loadForOwner('partner', 'pt1')
    const callsBefore = getMock.mock.calls.length
    postMock.mockRejectedValue(new Error('The author user id does not name an active user.'))

    const res = await store.create('a note')

    expect(res.isSuccess).toBe(false)
    expect(getMock.mock.calls.length).toBe(callsBefore)
    expect(store.saving).toBe(false)
  })

  it('refuses when no record is selected', async () => {
    const store = useNotesPanelStore()

    const res = await store.create('a note')

    expect(res.isSuccess).toBe(false)
    expect(postMock).not.toHaveBeenCalled()
  })
})

describe('useNotesPanelStore.retract', () => {
  it('deletes by id and reloads the feed', async () => {
    const store = useNotesPanelStore()
    await store.loadForOwner('project', 'p1')

    await store.retract('n1')

    expect(delMock).toHaveBeenCalledWith('/api/notes/n1')
    expect(lastParams()).toMatchObject({ projectIds: ['p1'], pageNumber: 1 })
  })

  it('reports failure and stops saving', async () => {
    const store = useNotesPanelStore()
    await store.loadForOwner('project', 'p1')
    delMock.mockRejectedValue(new Error('Forbidden'))

    const res = await store.retract('n1')

    expect(res.isSuccess).toBe(false)
    expect(store.saving).toBe(false)
  })
})

describe('useNotesPanelStore failure handling', () => {
  it('keeps the notes on screen when a page change fails', async () => {
    getMock.mockResolvedValue(page({ items: [note('a')], totalCount: 1, totalPages: 1 }))
    const store = useNotesPanelStore()
    await store.loadForOwner('partner', 'pt1')

    getMock.mockRejectedValue(new Error('Network down'))
    await store.setPage({ page: 1 })

    expect(store.items).toHaveLength(1)
    expect(store.loading).toBe(false)
  })
})

/**
 * The predicate driving the retract control, mirrored from `NotesPanel`. The
 * server refuses another author's note with a 403, so the control is offered
 * only where it would succeed — hiding a dead end, not hiding the note.
 */
function isMine(note: { author: { id: string } }, myId: string | null): boolean {
  return !!myId && note.author.id === myId
}

describe('the own-note predicate', () => {
  it('is true for your own note', () => {
    expect(isMine({ author: { id: ME } }, ME)).toBe(true)
  })

  it('is false for another author', () => {
    expect(isMine({ author: { id: 'someone-else' } }, ME)).toBe(false)
  })

  it('is false when the caller has no local user id', () => {
    // Nobody is not the author — the server says the same, refusing rather
    // than throwing when it cannot resolve the actor.
    expect(isMine({ author: { id: ME } }, null)).toBe(false)
  })
})
