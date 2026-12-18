// @vitest-environment nuxt
import { describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()` — which in this
// nuxt-environment sandbox never settles, hanging the whole file's
// `beforeAll` (see UserMenu.test.ts for the same fix). This component has
// nothing to do with auth; this just clears the runway so its own tests can
// mount at all.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: vi.fn(), del: vi.fn() }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: () => true,
  id: { value: 'u1' },
}))
mockNuxtImport('useAppConfirm', () => () => ({ require: vi.fn() }))

import NotesPanel from '~~/layers/notes/components/NotesPanel.vue'
import { useNotesPanelStore } from '~~/layers/notes/stores/useNotesPanelStore'

/**
 * A failed read must not render as a record nobody has written about.
 *
 * `loadForOwner` empties `items` before loading, and `load`'s catch keeps whatever
 * it holds so a failed PAGE CHANGE does not wipe the feed being read. On a first
 * read that leaves nothing, and the panel used to answer "No notes yet — record
 * what happened", which describes the data rather than the failure.
 *
 * The trigger that surfaced this was a partner whose contact roster is spread into
 * the query string past Kestrel's 8 KB request line, but the fix is not about that
 * number: a 500, a dropped connection and an expired session all failed the same
 * silent way, and all arrive here as a rejected request.
 *
 * THE FAILING READ IS ALWAYS DRIVEN THROUGH AN AWAITED ACTION, never through the
 * mount. `onMounted` calls `loadForOwner` and discards the promise, so a rejection
 * armed before mounting is handed to nothing that awaits it and the runner reports
 * an unhandled rejection instead of the assertion. Mounting on a resolving mock and
 * failing afterwards exercises the same branch without that noise.
 */
const EMPTY_PAGE = { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0 }

async function mountPanel() {
  setActivePinia(createPinia())
  getMock.mockResolvedValue(EMPTY_PAGE)

  const wrapper = await mountSuspended(NotesPanel, {
    props: { ownerKind: 'partner', ownerId: 'p1', ownerName: 'Hilal Trust' },
    global: {
      stubs: { NoteCreateModal: true, NoteEntry: true },
    },
  })
  await flushPromises()
  return wrapper
}

/** Re-reads the panel's own owner with whatever the mock is now set to do. */
async function reload() {
  await useNotesPanelStore().loadForOwner('partner', 'p1')
  await flushPromises()
}

// No shared `beforeEach` reset: every test arms the mock itself, and each one that
// arms a rejection resets it before finishing. Resetting a rejecting mock from a
// hook instead leaves the runner reporting an unhandled rejection against whichever
// test happened to be running, which is a failure that says nothing about the code.

describe('the notes panel store on a failed read', () => {
  it('records the failure and holds no rows', async () => {
    setActivePinia(createPinia())
    getMock.mockRejectedValue(new Error('Request line too long'))

    const store = useNotesPanelStore()
    await store.loadForOwner('partner', 'p1')

    expect(store.failed).toBe(true)
    expect(store.items).toEqual([])
  })

  it('clears the failure once a read succeeds', async () => {
    setActivePinia(createPinia())
    getMock.mockRejectedValue(new Error('Request line too long'))

    const store = useNotesPanelStore()
    await store.loadForOwner('partner', 'p1')
    expect(store.failed).toBe(true)

    getMock.mockReset()
    getMock.mockResolvedValue(EMPTY_PAGE)
    await store.loadForOwner('partner', 'p1')

    expect(store.failed).toBe(false)
  })
})

describe('NotesPanel when the feed cannot be read', () => {
  it('says the notes could not be loaded rather than that there are none', async () => {
    const wrapper = await mountPanel()

    getMock.mockReset()
    getMock.mockRejectedValue(new Error('Request line too long'))
    await reload()

    expect(wrapper.text()).toContain('Notes could not be loaded')
    expect(wrapper.text()).not.toContain('No notes yet')
    // Printed as a failed statement (alert mark), not in the empty state's shape.
    expect(wrapper.find('.ledger-bar-alert').exists()).toBe(true)
  })

  it('still says there are none when the read succeeds and is empty', async () => {
    const wrapper = await mountPanel()

    expect(wrapper.text()).toContain('No notes yet')
    expect(wrapper.text()).not.toContain('Notes could not be loaded')
    expect(wrapper.find('.ledger-bar-alert').exists()).toBe(false)
  })

  /** The toast `useApi` raised is gone in seconds; the panel is what the reader still has. */
  it('offers a reload that retries the same owner and clears the failure', async () => {
    const wrapper = await mountPanel()

    getMock.mockReset()
    getMock.mockRejectedValue(new Error('Request line too long'))
    await reload()

    getMock.mockReset()
    getMock.mockResolvedValue(EMPTY_PAGE)

    const retry = wrapper.findAll('button').find((b) => b.text().includes('Try again'))
    expect(retry).toBeDefined()

    await retry!.trigger('click')
    await flushPromises()

    // The same owner, not a wider or narrower read.
    expect(getMock).toHaveBeenCalledWith(
      expect.anything(),
      expect.objectContaining({ partnerIds: ['p1'] }),
    )
    expect(wrapper.text()).not.toContain('Notes could not be loaded')
    expect(wrapper.text()).toContain('No notes yet')
  })
})
