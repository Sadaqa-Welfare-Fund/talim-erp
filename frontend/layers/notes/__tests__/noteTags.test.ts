/**
 * Tags on a note. A note is append-only, so the WRITE is the one place tags are chosen: the composer carries them
 * and both stores' `create` send them (an untagged write sends no key). Every feed entry names its tags, and the
 * list filters on them (AND).
 *
 * Mounted with real stores against a mocked `useApi`, as `noteCreateModalFollowUp.test.ts` is, so the assertions
 * are on the request the endpoint would receive. `CatalogueSelect` is stubbed to a controlled `v-model`: its own
 * behaviour is `CatalogueSelect.test.ts`'s.
 */
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { computed, defineComponent, h, nextTick } from 'vue'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const ensureLoadedMock = vi.hoisted(() => vi.fn())

mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, del: vi.fn() }))
mockNuxtImport('useAppToast', () => () => ({ success: vi.fn(), error: vi.fn() }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: () => true,
  id: computed(() => 'u-me'),
  displayName: computed(() => 'Ana Silva'),
}))

vi.mock('~~/layers/shared/composables/useCataloguesStore', () => ({
  useCataloguesStore: () => ({
    ensureLoaded: ensureLoadedMock,
    options: () => [{ id: 'tt-1', name: 'Follow-up' }],
  }),
}))

vi.mock('~~/layers/shared/composables/useSrmAccess', () => ({
  useSrmAccess: () => ({ canRead: () => true }),
}))

import NoteCreateModal from '~~/layers/notes/components/NoteCreateModal.vue'
import NoteEntry from '~~/layers/notes/components/NoteEntry.vue'
import { useNotesListStore } from '~~/layers/notes/stores/useNotesListStore'
import { useNotesPanelStore } from '~~/layers/notes/stores/useNotesPanelStore'
import type { Note } from '~~/layers/notes/types/note'

const URGENT = { id: 't-urgent', name: 'Urgent', code: null }
const DONOR = { id: 't-donor', name: 'Donor', code: null }

function note(overrides: Partial<Note> = {}): Note {
  return {
    id: 'n1',
    body: 'Delivery van turned away at the border.',
    author: { id: 'u-me', name: 'Felipe A' },
    partner: { id: 'p1', name: 'Acme Relief' },
    campaign: null,
    project: null,
    contact: null,
    task: null,
    isIncident: false,
    followUpRequired: false,
    followUp: null,
    tags: [],
    documents: [],
    createdOnUtc: '2026-07-29T14:22:10.482Z',
    createdBy: null,
    ...overrides,
  }
}

const lastParams = () => getMock.mock.calls.at(-1)![1] as Record<string, unknown>
const lastBody = () => postMock.mock.calls.at(-1)![1] as Record<string, unknown>

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
  postMock.mockReset()
  postMock.mockResolvedValue(note())
  ensureLoadedMock.mockReset()
})

describe('a note write carries its tags', () => {
  it('the list store sends the chosen tags as tagIds', async () => {
    await useNotesListStore().create('Kickoff', { kind: 'partner', id: 'p1' }, { tagIds: ['t-urgent', 't-donor'] })
    expect(lastBody().tagIds).toEqual(['t-urgent', 't-donor'])
  })

  it('the panel store sends the chosen tags as tagIds', async () => {
    const panel = useNotesPanelStore()
    await panel.loadForOwner('partner', 'p1')
    await panel.create('Kickoff', { tagIds: ['t-donor'] })
    expect(lastBody().tagIds).toEqual(['t-donor'])
  })

  // Append-only: an untagged note is simply written without the key, as the follow-up is.
  it('sends no tagIds key for an untagged note, from either store', async () => {
    await useNotesListStore().create('Kickoff', { kind: 'partner', id: 'p1' }, { tagIds: [] })
    expect(lastBody()).not.toHaveProperty('tagIds')

    const panel = useNotesPanelStore()
    await panel.loadForOwner('partner', 'p1')
    await panel.create('Kickoff')
    expect(lastBody()).not.toHaveProperty('tagIds')
  })
})

describe('the composer offers tags', () => {
  /** Captures the tag field's model so a test can choose tags in one line. */
  let tagModel: { value: string[] } | null = null
  const CatalogueSelectStub = defineComponent({
    props: { modelValue: { type: Array, default: () => [] }, catalogue: { type: String, default: '' } },
    emits: ['update:modelValue'],
    setup(props, { emit }) {
      if (props.catalogue === 'tag') {
        tagModel = {
          get value() { return props.modelValue as string[] },
          set value(v: string[]) { emit('update:modelValue', v) },
        }
      }
      return () => h('div', { class: `catalogue-${props.catalogue}` })
    },
  })
  const Passthrough = defineComponent({ setup: (_, { slots }) => () => h('div', slots.body?.()) })

  async function open() {
    await useNotesPanelStore().loadForOwner('partner', 'o1')
    const wrapper = mount(NoteCreateModal, {
      props: { visible: true, ownerKind: 'partner', ownerId: 'o1', ownerName: 'Acme Relief' },
      global: {
        stubs: {
          UModal: Passthrough, UTextarea: true, UInput: true, UCheckbox: true, NoteOwnerPicker: true,
          NoteFollowUpFields: true, CatalogueSelect: CatalogueSelectStub, NoteAttachmentsField: true,
        },
      },
    })
    const vm = wrapper.vm as unknown as { onShow: () => void, onSubmit: () => Promise<void>, body: string }
    vm.onShow()
    await nextTick()
    return { wrapper, vm }
  }

  beforeEach(() => {
    tagModel = null
  })

  it('renders a multiple tag field', async () => {
    const { wrapper } = await open()
    expect(wrapper.find('.catalogue-tag').exists()).toBe(true)
  })

  it('loads the tag catalogue when it opens', async () => {
    await open()
    expect(ensureLoadedMock).toHaveBeenCalledWith(expect.arrayContaining(['tag']))
  })

  it('sends the chosen tags with the note', async () => {
    const { vm } = await open()
    vm.body = 'Kickoff'
    tagModel!.value = ['t-urgent']
    await nextTick()
    await vm.onSubmit()
    expect(lastBody().tagIds).toEqual(['t-urgent'])
  })

  it('starts every new note untagged', async () => {
    const { vm } = await open()
    tagModel!.value = ['t-urgent']
    await nextTick()
    vm.onShow()
    await nextTick()
    expect(tagModel!.value).toEqual([])
  })

  it('binds the field as a multiple tag CatalogueSelect', () => {
    const src = readFileSync(join(__dirname, '..', 'components', 'NoteCreateModal.vue'), 'utf8')
    const field = (src.match(/<CatalogueSelect\b[\s\S]*?\/?>/g) ?? []).find(t => t.includes('catalogue="tag"')) ?? ''
    expect(field).toMatch(/\bmultiple\b/)
  })
})

describe('a feed entry names its tags', () => {
  const NuxtLinkStub = defineComponent({
    props: { to: { type: String, required: true } },
    setup: (props, { slots }) => () => h('a', { href: props.to }, slots.default?.()),
  })
  const mountEntry = (n: Note) =>
    mount(NoteEntry, { props: { note: n }, global: { stubs: { NuxtLink: NuxtLinkStub, Button: true } } })

  it('renders each tag by name', () => {
    const text = mountEntry(note({ tags: [URGENT, DONOR] })).text()
    expect(text).toContain('Urgent')
    expect(text).toContain('Donor')
  })

  it('renders no tag row when the note has none', () => {
    expect(mountEntry(note()).find('[data-test="note-tags"]').exists()).toBe(false)
  })
})

describe('the notes list filters by tag', () => {
  it('sends the chosen tags as tagIds', async () => {
    const store = useNotesListStore()
    store.tagIds = ['t-urgent', 't-donor']
    await store.fetch()
    expect(lastParams().tagIds).toEqual(['t-urgent', 't-donor'])
  })

  it('omits tagIds when no tag is chosen', async () => {
    await useNotesListStore().fetch()
    expect(lastParams()).not.toHaveProperty('tagIds')
  })

  it('counts a chosen tag as an active filter', () => {
    const store = useNotesListStore()
    store.tagIds = ['t-urgent']
    expect(store.hasActiveFilters).toBe(true)
  })

  it('clears the tags on reset', async () => {
    const store = useNotesListStore()
    store.tagIds = ['t-urgent']
    await store.resetFilters()
    expect(store.tagIds).toEqual([])
    expect(lastParams()).not.toHaveProperty('tagIds')
  })

  describe('the list page', () => {
    const page = readFileSync(join(__dirname, '..', 'pages', 'notes', 'index.vue'), 'utf8')

    it('offers a tag filter bound to the store', () => {
      expect(page).toMatch(/v-model="notes\.tagIds"[\s\S]*?:items="tagFilterItems"/)
      // A retired tag still selected keeps its name, because the options come from the rows on screen too.
      expect(page).toMatch(/cat\.optionsForFilter\('tag', notes\.tagIds, notes\.items\.flatMap\(/)
    })

    it('loads the tag catalogue for the filter', () => {
      expect(page).toMatch(/ensureLoaded\(\[[^\]]*'tag'[^\]]*\]\)/)
    })
  })
})
