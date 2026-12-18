/**
 * Tags on a document. Chosen at upload (multipart: one repeated `tagIds` field per tag) and replaced in full by the
 * metadata edit — the PUT clears every tag when `tagIds` is omitted, so the edit ALWAYS sends it. Each row names its
 * tags, the details dialog lists them, and the library filters on them (AND).
 *
 * The stores run for real against a mocked `useApi`, so the assertions are on the request the endpoint would get.
 * `CatalogueSelect` is stubbed to a controlled `v-model`: its own behaviour is `CatalogueSelect.test.ts`'s.
 */
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent, h, nextTick } from 'vue'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
const ensureLoadedMock = vi.hoisted(() => vi.fn())

mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, put: putMock, del: vi.fn() }))

vi.mock('~~/layers/shared/composables/useCataloguesStore', () => ({
  useCataloguesStore: () => ({
    ensureLoaded: ensureLoadedMock,
    options: () => [],
  }),
}))

import DocumentUploadModal from '~~/layers/documents/components/DocumentUploadModal.vue'
import DocumentEditModal from '~~/layers/documents/components/DocumentEditModal.vue'
import DocumentDetailsDialog from '~~/layers/documents/components/DocumentDetailsDialog.vue'
import { useDocumentsListStore } from '~~/layers/documents/stores/useDocumentsListStore'
import { useDocumentsPanelStore } from '~~/layers/documents/stores/useDocumentsPanelStore'
import type { Document } from '~~/layers/documents/types/document'

const URGENT = { id: 't-urgent', name: 'Urgent', code: null }
const DONOR = { id: 't-donor', name: 'Donor', code: null }

function doc(overrides: Partial<Document> = {}): Document {
  return {
    id: 'd1',
    title: 'Signed MoU',
    description: null,
    documentType: { id: 'dt-1', name: 'MoU' },
    uploadedBy: { id: 'u1', name: 'Ana Silva' },
    partner: { id: 'p1', name: 'Acme Relief' },
    campaign: null,
    project: null,
    contact: null,
    task: null,
    originalFileName: 'mou.pdf',
    contentType: 'application/pdf',
    sizeBytes: 2048,
    tags: [],
    notes: [],
    createdOnUtc: '2026-07-29T14:22:10.482Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

const aFile = () => new File([new Uint8Array([0x25, 0x50, 0x44, 0x46])], 'mou.pdf', { type: 'application/pdf' })
const upload = { file: aFile(), title: 'Signed MoU', documentTypeId: 'dt-1', description: null }
const lastForm = () => postMock.mock.calls.at(-1)![1] as FormData
const lastPut = () => putMock.mock.calls.at(-1)![1] as Record<string, unknown>
const lastParams = () => getMock.mock.calls.at(-1)![1] as Record<string, unknown>

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
  postMock.mockReset()
  postMock.mockResolvedValue(doc())
  putMock.mockReset()
  putMock.mockResolvedValue(doc())
  ensureLoadedMock.mockReset()
})

describe('an upload carries its tags', () => {
  it('the list store sends one tagIds field per tag', async () => {
    await useDocumentsListStore().create({ ...upload, owner: { kind: 'partner', id: 'p1' }, tagIds: ['t-urgent', 't-donor'] })
    expect(lastForm().getAll('tagIds')).toEqual(['t-urgent', 't-donor'])
  })

  it('the panel store sends one tagIds field per tag', async () => {
    const panel = useDocumentsPanelStore()
    await panel.loadForOwner('partner', 'p1')
    await panel.create({ ...upload, tagIds: ['t-donor'] })
    expect(lastForm().getAll('tagIds')).toEqual(['t-donor'])
  })

  it('sends no tagIds field for an untagged upload', async () => {
    await useDocumentsListStore().create({ ...upload, owner: { kind: 'partner', id: 'p1' } })
    expect(lastForm().has('tagIds')).toBe(false)
  })
})

describe('an edit replaces the tags in full', () => {
  it('the list store sends the tagIds it is given', async () => {
    await useDocumentsListStore().update('d1', { title: 'T', documentTypeId: 'dt-1', description: null, tagIds: ['t-urgent'] })
    expect(lastPut().tagIds).toEqual(['t-urgent'])
  })

  it('the panel store sends the tagIds it is given', async () => {
    await useDocumentsPanelStore().update('d1', { title: 'T', documentTypeId: 'dt-1', description: null, tagIds: [] })
    expect(lastPut()).toHaveProperty('tagIds', [])
  })
})

/** Captures the tag field's model so a test can choose tags in one line. */
let tagModel: { value: string[] } | null = null
const CatalogueSelectStub = defineComponent({
  props: {
    modelValue: { type: [Array, String], default: () => [] },
    catalogue: { type: String, default: '' },
    initial: { type: [Array, Object], default: undefined },
  },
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
const stubs = {
  UModal: Passthrough, UInput: true, UTextarea: true, UButton: true, UIcon: true,
  DocumentOwnerPicker: true, CatalogueSelect: CatalogueSelectStub, NuxtLink: true,
}

describe('the upload dialog offers tags', () => {
  type UploadVm = {
    onShow: () => void
    onSubmit: () => void
    file: File | null
    form: { title: string, documentTypeId: string, description: string }
  }

  async function open() {
    const wrapper = mount(DocumentUploadModal, {
      props: { visible: true, ownerKind: 'partner', ownerId: 'p1', ownerName: 'Acme Relief' },
      global: { stubs },
    })
    const vm = wrapper.vm as unknown as UploadVm
    vm.onShow()
    await nextTick()
    return { wrapper, vm }
  }

  beforeEach(() => {
    tagModel = null
  })

  it('renders a tag field', async () => {
    const { wrapper } = await open()
    expect(wrapper.find('.catalogue-tag').exists()).toBe(true)
  })

  it('loads the tag catalogue', async () => {
    await open()
    expect(ensureLoadedMock).toHaveBeenCalledWith(expect.arrayContaining(['tag']))
  })

  it('emits the chosen tags with the upload', async () => {
    const { wrapper, vm } = await open()
    vm.file = aFile()
    vm.form.title = 'Signed MoU'
    vm.form.documentTypeId = 'dt-1'
    tagModel!.value = ['t-urgent']
    await nextTick()
    vm.onSubmit()
    const [payload] = wrapper.emitted('submit')!.at(-1) as [{ tagIds: string[] }]
    expect(payload.tagIds).toEqual(['t-urgent'])
  })

  it('starts every upload untagged', async () => {
    const { vm } = await open()
    tagModel!.value = ['t-urgent']
    await nextTick()
    vm.onShow()
    await nextTick()
    expect(tagModel!.value).toEqual([])
  })

  it('binds the field as a multiple tag CatalogueSelect', () => {
    const src = readFileSync(join(__dirname, '..', 'components', 'DocumentUploadModal.vue'), 'utf8')
    const field = (src.match(/<CatalogueSelect\b[\s\S]*?\/?>/g) ?? []).find(t => t.includes('catalogue="tag"')) ?? ''
    expect(field).toMatch(/\bmultiple\b/)
  })
})

describe('the edit dialog replaces the tags', () => {
  type EditVm = { onShow: () => void, onSubmit: () => void }

  async function open(d: Document) {
    const wrapper = mount(DocumentEditModal, { props: { visible: true, document: d }, global: { stubs } })
    const vm = wrapper.vm as unknown as EditVm
    vm.onShow()
    await nextTick()
    return { wrapper, vm }
  }

  const submitted = (wrapper: Awaited<ReturnType<typeof open>>['wrapper']) =>
    (wrapper.emitted('submit')!.at(-1) as [Record<string, unknown>])[0]

  beforeEach(() => {
    tagModel = null
  })

  it('prefills the tags the document holds, by id', async () => {
    await open(doc({ tags: [URGENT, DONOR] }))
    expect(tagModel!.value).toEqual(['t-urgent', 't-donor'])
  })

  it('sends the changed tags', async () => {
    const { wrapper, vm } = await open(doc({ tags: [URGENT] }))
    tagModel!.value = ['t-urgent', 't-donor']
    await nextTick()
    vm.onSubmit()
    expect(submitted(wrapper).tagIds).toEqual(['t-urgent', 't-donor'])
  })

  // Full replace: a payload without tagIds would wipe the tags of every document saved from this dialog.
  it('sends an empty tagIds rather than omitting it', async () => {
    const { wrapper, vm } = await open(doc())
    vm.onSubmit()
    expect(submitted(wrapper)).toHaveProperty('tagIds', [])
  })

  it('keeps the tags the document already holds selectable, retired or not', () => {
    const src = readFileSync(join(__dirname, '..', 'components', 'DocumentEditModal.vue'), 'utf8')
    const field = (src.match(/<CatalogueSelect\b[\s\S]*?\/?>/g) ?? []).find(t => t.includes('catalogue="tag"')) ?? ''
    expect(field).toMatch(/\bmultiple\b/)
    expect(field).toMatch(/:initial="props\.document\.tags"/)
  })
})

describe('a document names its tags', () => {
  const mountDetails = (d: Document) =>
    mount(DocumentDetailsDialog, { props: { visible: true, document: d }, global: { stubs } })

  it('the details dialog lists each tag by name', () => {
    const text = mountDetails(doc({ tags: [URGENT, DONOR] })).text()
    expect(text).toContain('Urgent')
    expect(text).toContain('Donor')
  })

  it('the details dialog shows no tag row when there are none', () => {
    expect(mountDetails(doc()).find('[data-test="document-tags"]').exists()).toBe(false)
  })

  it('the list row renders the tags', () => {
    const page = readFileSync(join(__dirname, '..', 'pages', 'documents', 'index.vue'), 'utf8')
    expect(page).toMatch(/<TagChips :tags="data\.tags"/)
  })

  it('the record panel row renders the tags', () => {
    const panel = readFileSync(join(__dirname, '..', 'components', 'DocumentsPanel.vue'), 'utf8')
    expect(panel).toMatch(/<TagChips :tags="data\.tags"/)
  })
})

describe('the documents list filters by tag', () => {
  it('sends the chosen tags as tagIds', async () => {
    const store = useDocumentsListStore()
    store.tagIds = ['t-urgent', 't-donor']
    await store.fetch()
    expect(lastParams().tagIds).toEqual(['t-urgent', 't-donor'])
  })

  it('omits tagIds when no tag is chosen', async () => {
    await useDocumentsListStore().fetch()
    expect(lastParams()).not.toHaveProperty('tagIds')
  })

  it('counts a chosen tag as an active filter', () => {
    const store = useDocumentsListStore()
    store.tagIds = ['t-urgent']
    expect(store.hasActiveFilters).toBe(true)
  })

  it('clears the tags on reset', async () => {
    const store = useDocumentsListStore()
    store.tagIds = ['t-urgent']
    await store.resetFilters()
    expect(store.tagIds).toEqual([])
    expect(lastParams()).not.toHaveProperty('tagIds')
  })

  // The tag filter sits in the desktop Filters popover; the bar keeps the search and the type.
  describe('the list Filters popover', () => {
    const page = readFileSync(join(__dirname, '..', 'components', 'DocumentFilters.vue'), 'utf8')

    it('offers a tag filter bound to the store', () => {
      expect(page).toMatch(/v-model="store\.tagIds"[\s\S]*?:items="tagItems"/)
      // A retired tag still selected keeps its name, because the options come from the rows on screen too.
      expect(page).toMatch(/cat\.optionsForFilter\('tag', store\.tagIds, store\.items\.flatMap\(/)
    })

    it('loads the tag catalogue for the filter', () => {
      expect(page).toMatch(/ensureLoaded\(\[[^\]]*'tag'[^\]]*\]\)/)
    })
  })
})
