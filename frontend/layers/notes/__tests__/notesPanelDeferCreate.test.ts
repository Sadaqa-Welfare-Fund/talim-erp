// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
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

const CREATE_STUB = {
  props: ['visible', 'ownerKind', 'ownerId', 'ownerName'],
  template: '<div data-test="note-create" />',
}

async function mountPanel(props: Record<string, unknown> = {}) {
  setActivePinia(createPinia())
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0 })
  const wrapper = await mountSuspended(NotesPanel, {
    props: { ownerKind: 'contact', ownerId: 'c1', ownerName: 'Amina', ...props },
    global: {
      stubs: { NoteCreateModal: CREATE_STUB, AppEmptyState: true, NoteEntry: true },
    },
  })
  await flushPromises()
  return wrapper
}

const newNote = (w: Awaited<ReturnType<typeof mountPanel>>) =>
  w.findAll('button').find((b) => b.text().includes('New Note'))

beforeEach(() => getMock.mockReset())

describe('NotesPanel creation, by default', () => {
  it('mounts its own modal and opens it', async () => {
    const wrapper = await mountPanel()

    // The five detail strips mount this panel directly and must keep behaving
    // exactly as before.
    expect(wrapper.findComponent(CREATE_STUB).exists()).toBe(true)
    await newNote(wrapper)!.trigger('click')
    expect(wrapper.findComponent(CREATE_STUB).props('visible')).toBe(true)
    expect(wrapper.emitted('create-request')).toBeUndefined()
  })
})

describe('NotesPanel creation, deferred', () => {
  it('does not mount a modal at all', async () => {
    const wrapper = await mountPanel({ deferCreate: true })

    // Two modals for one act, one of them invisible under the other, is how a
    // dismiss lands on the wrong one. The host owns it instead.
    expect(wrapper.findComponent(CREATE_STUB).exists()).toBe(false)
  })

  it('asks the host instead of opening one', async () => {
    const wrapper = await mountPanel({ deferCreate: true })

    await newNote(wrapper)!.trigger('click')

    expect(wrapper.emitted('create-request')).toHaveLength(1)
    expect(wrapper.findComponent(CREATE_STUB).exists()).toBe(false)
  })
})
