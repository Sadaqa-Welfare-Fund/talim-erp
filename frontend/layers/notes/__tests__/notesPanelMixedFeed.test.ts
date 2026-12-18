import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mount } from '@vue/test-utils'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent, h } from 'vue'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: vi.fn(), del: vi.fn() }))
mockNuxtImport('useMyAccess', () => () => ({ id: ref('u-me'), hasPermission: () => true }))
mockNuxtImport('useAppToast', () => () => ({ success: vi.fn(), error: vi.fn() }))
mockNuxtImport('useAppConfirm', () => () => ({ require: vi.fn() }))

import NotesPanel from '~~/layers/notes/components/NotesPanel.vue'

/**
 * Whether a panel names each note's record.
 *
 * `NoteEntry.showOwner` is off by default because "in a panel the owner IS the
 * page you are on" — true of every panel until one was given related records.
 * With two kinds sharing a feed it is the only thing telling a partner's note
 * from its contact's; with one kind it is the page's own title on every row.
 *
 * `NoteEntry` is stubbed to capture the prop it is handed, which is the decision
 * under test — the chip's own rendering belongs to `NoteEntry`.
 */
const ownerFlags: boolean[] = []

const NoteEntryStub = defineComponent({
  props: { note: { type: Object, required: true }, showOwner: { type: Boolean, default: false } },
  setup: (props) => {
    ownerFlags.push(props.showOwner)
    return () => h('div', { class: 'note' }, String(props.note.id))
  },
})

const Stub = defineComponent({ setup: (_, { slots }) => () => h('div', slots.default?.()) })

function note(id: string) {
  return {
    id,
    body: 'A note',
    author: { id: 'u-me', name: 'Felipe A' },
    createdOnUtc: '2026-07-29T14:22:10.482Z',
    partner: null,
    campaign: null,
    project: null,
    contact: null,
    task: null,
  }
}

function mountPanel(relatedOwners?: Record<string, string[]>) {
  return mount(NotesPanel, {
    props: { ownerKind: 'partner', ownerId: 'p1', ownerName: 'Acme Relief', relatedOwners },
    global: {
      stubs: {
        NoteEntry: NoteEntryStub,
        NoteCreateModal: true,
        AppEmptyState: true,
        AppPaginator: true,
        USeparator: true,
        UButton: Stub,
      },
    },
  })
}

describe('NotesPanel mixed feed', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    getMock.mockReset()
    ownerFlags.length = 0
    getMock.mockResolvedValue({
      items: [note('n1'), note('n2')],
      page: 1,
      pageSize: 5,
      totalCount: 2,
      totalPages: 1,
    })
  })

  it('names each note\'s record when related records were supplied', async () => {
    const wrapper = mountPanel({ contact: ['c1', 'c2'] })
    await flushPromises()

    expect(wrapper.findAll('.note').length).toBeGreaterThan(0)
    expect(ownerFlags.every((flag) => flag)).toBe(true)
  })

  it('stays quiet when the panel has a single owner', async () => {
    mountPanel()
    await flushPromises()

    expect(ownerFlags.length).toBeGreaterThan(0)
    expect(ownerFlags.some((flag) => flag)).toBe(false)
  })

  /** A partner with no contacts must read exactly like the other four pages. */
  it('stays quiet when the related list is empty', async () => {
    mountPanel({ contact: [] })
    await flushPromises()

    expect(ownerFlags.some((flag) => flag)).toBe(false)
  })

  it('sends both filters on mount when related records were supplied', async () => {
    mountPanel({ contact: ['c1'] })
    await flushPromises()

    const params = getMock.mock.calls.at(-1)![1] as Record<string, unknown>
    expect(params.partnerIds).toEqual(['p1'])
    expect(params.contactIds).toEqual(['c1'])
  })

  it('sends the owner alone on mount when none were supplied', async () => {
    mountPanel()
    await flushPromises()

    const params = getMock.mock.calls.at(-1)![1] as Record<string, unknown>
    expect(params.partnerIds).toEqual(['p1'])
    expect(params).not.toHaveProperty('contactIds')
  })

  /**
   * The count comes from the server's total for the whole query, so a mixed feed
   * reports both kinds — which is why each entry has to name its record.
   */
  it('reports the server total for the union', async () => {
    getMock.mockResolvedValue({
      items: [note('n1')],
      page: 1,
      pageSize: 5,
      totalCount: 12,
      totalPages: 3,
    })

    const wrapper = mountPanel({ contact: ['c1'] })
    await flushPromises()

    expect(wrapper.text()).toContain('12 notes')
  })
})

/** Vue Test Utils' helper is not auto-imported here. */
async function flushPromises() {
  await new Promise((resolve) => setTimeout(resolve, 0))
}
