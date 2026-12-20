// @vitest-environment nuxt
/**
 * The documents list's filters on a phone: a square button in the bar,
 * counting what is set, opening a bottom sheet with every filter — the record
 * (kind as chips, then the record), Type and Tags as rows opening a
 * full-screen picker, the uploader, and the uploaded-between window. Picks
 * stay in the sheet until Show documents applies them with one fetch.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { flushPromises } from '@vue/test-utils'
import { defineComponent, h } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

const CATALOGUE: Record<string, { id: string, name: string }[]> = {
  documentType: [{ id: 't1', name: 'Contract' }, { id: 't2', name: 'Report' }],
  tag: [{ id: 'g1', name: 'Gaza' }, { id: 'g2', name: 'Winter' }],
}
mockNuxtImport('useCataloguesStore', () => () => ({
  ensureLoaded: vi.fn(),
  options: (type: string) => CATALOGUE[type] ?? [],
  optionsForFilter: (type: string) => CATALOGUE[type] ?? [],
  resolve: (type: string, id: string) => CATALOGUE[type]?.find((o) => o.id === id)?.name ?? id,
}))

import DocumentFiltersSheet from '~~/layers/documents/components/DocumentFiltersSheet.vue'
import { useDocumentsListStore } from '~~/layers/documents/stores/useDocumentsListStore'

/** The sheet, its slots drawn in place while open. */
const SlideoverStub = defineComponent({
  name: 'USlideover',
  props: { open: Boolean, title: String, side: String },
  emits: ['update:open'],
  setup: (p, { slots }) => () => h('div', [
    slots.default?.(),
    p.open ? h('section', { 'data-test': 'sheet', 'data-side': p.side }, [h('h2', p.title), slots.body?.(), slots.footer?.()]) : null,
  ]),
})

/** The full-screen picker: shows its title and picks `pick` on click. */
const PickerStub = defineComponent({
  name: 'PartnerFilterPicker',
  props: { open: Boolean, title: String, multiple: Boolean, modelValue: [String, Array, null], items: Array },
  emits: ['update:open', 'update:modelValue'],
  setup: (p, { emit }) => () => p.open
    ? h('button', {
        'data-test': 'picker',
        'data-title': p.title,
        onClick: () => emit('update:modelValue', [(p.items as { id: string }[])[0]!.id]),
      })
    : null,
})

/** A record picker, reduced to its id and a button that picks `x1`. */
const recordStub = (name: string, idProp: string) => defineComponent({
  name,
  props: { [idProp]: String },
  emits: [`update:${idProp}`],
  setup: (p, { emit }) => () => h('button', {
    'data-test': `record-${name}`,
    'data-value': p[idProp] ?? '',
    onClick: () => emit(`update:${idProp}`, 'x1'),
  }),
})

const UserStub = defineComponent({
  name: 'UserPicker',
  props: { userId: String, label: String },
  emits: ['update:userId'],
  setup: (p, { emit }) => () => h('button', {
    'data-test': 'uploader',
    'data-value': p.userId ?? '',
    onClick: () => emit('update:userId', 'u7'),
  }, p.label),
})

type Store = ReturnType<typeof useDocumentsListStore>
type Filters = Partial<Pick<Store, 'search' | 'owner' | 'documentTypeIds' | 'tagIds' | 'uploadedByUserId' | 'createdFrom' | 'createdTo'>>

async function mountSheet(filters: Filters = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = useDocumentsListStore()
  Object.assign(store, filters)
  const wrapper = await mountSuspended(DocumentFiltersSheet, {
    global: {
      plugins: [pinia],
      stubs: {
        USlideover: SlideoverStub,
        PartnerFilterPicker: PickerStub,
        UserPicker: UserStub,
        ContactPartnerPicker: recordStub('ContactPartnerPicker', 'partnerId'),
        ProjectCampaignPicker: recordStub('ProjectCampaignPicker', 'campaignId'),
        ProjectPicker: recordStub('ProjectPicker', 'projectId'),
        ContactPicker: recordStub('ContactPicker', 'contactId'),
        TaskPicker: recordStub('TaskPicker', 'taskId'),
      },
    },
  })
  return { wrapper, store }
}
type Wrapper = Awaited<ReturnType<typeof mountSheet>>['wrapper']

const trigger = (w: Wrapper) => w.find('[data-test="document-filters-phone-trigger"]')

async function open(w: Wrapper) {
  await trigger(w).trigger('click')
  await flushPromises()
  return w.find('[data-test="sheet"]')
}

const kindChip = (w: Wrapper, label: string) =>
  w.find('[data-test="sheet-kind"]').findAll('button').find((b) => b.text() === label)!

const row = (w: Wrapper, label: string) =>
  w.findAll('[data-test="sheet-row"]').find((b) => b.text().startsWith(label))!

const listCalls = () => (getMock.mock.calls as unknown as [string, Record<string, unknown>][])
  .filter(([path]) => path === '/api/documents')

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
})

describe('DocumentFiltersSheet trigger', () => {
  it('is an icon button named Filters when nothing is set', async () => {
    const { wrapper } = await mountSheet()
    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters')
    expect(wrapper.find('[data-test="document-filters-phone-count"]').exists()).toBe(false)
  })

  it('counts the record, type, tags, uploader and window, since the phone bar shows none of them', async () => {
    const { wrapper } = await mountSheet({
      owner: { kind: 'project', id: 'pr1' },
      documentTypeIds: ['t1'],
      tagIds: ['g1', 'g2'],
      uploadedByUserId: 'u1',
      createdFrom: '2026-01-01',
    })
    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters, 5 active')
    expect(wrapper.find('[data-test="document-filters-phone-count"]').text()).toBe('5')
  })

  it('opens a bottom sheet', async () => {
    const { wrapper } = await mountSheet()
    const sheet = await open(wrapper)
    expect(sheet.attributes('data-side')).toBe('bottom')
    expect(sheet.find('h2').text()).toBe('Filters')
  })
})

describe('DocumentFiltersSheet draft', () => {
  it('offers the five record kinds, the applied one pressed with its record', async () => {
    const { wrapper } = await mountSheet({ owner: { kind: 'project', id: 'pr1' } })
    await open(wrapper)
    const labels = wrapper.find('[data-test="sheet-kind"]').findAll('button').map((b) => b.text())
    expect(labels).toEqual(['Partner', 'Campaign', 'Project', 'Contact', 'Task'])
    expect(kindChip(wrapper, 'Project').attributes('aria-pressed')).toBe('true')
    expect(wrapper.find('[data-test="record-ProjectPicker"]').attributes('data-value')).toBe('pr1')
  })

  it('asks for no record until a kind is picked', async () => {
    const { wrapper } = await mountSheet()
    await open(wrapper)
    expect(wrapper.find('[data-test="sheet-record"]').exists()).toBe(false)

    await kindChip(wrapper, 'Contact').trigger('click')
    expect(wrapper.find('[data-test="record-ContactPicker"]').exists()).toBe(true)
  })

  it('switching kind drops the record; tapping the picked kind again clears it', async () => {
    const { wrapper } = await mountSheet({ owner: { kind: 'project', id: 'pr1' } })
    await open(wrapper)

    await kindChip(wrapper, 'Task').trigger('click')
    expect(wrapper.find('[data-test="record-TaskPicker"]').attributes('data-value')).toBe('')

    await kindChip(wrapper, 'Task').trigger('click')
    expect(kindChip(wrapper, 'Task').attributes('aria-pressed')).toBe('false')
    expect(wrapper.find('[data-test="sheet-record"]').exists()).toBe(false)
  })

  it('names the picked type and tags on their rows, each opening the full-screen picker', async () => {
    const { wrapper } = await mountSheet({ documentTypeIds: ['t2'], tagIds: ['g1', 'g2'] })
    await open(wrapper)
    expect(row(wrapper, 'Type').text()).toContain('Report')
    expect(row(wrapper, 'Tags').text()).toContain('Gaza, Winter')

    await row(wrapper, 'Type').trigger('click')
    expect(wrapper.find('[data-test="picker"]').attributes('data-title')).toBe('Type')
  })

  it('reads Any on a row with nothing picked', async () => {
    const { wrapper } = await mountSheet()
    await open(wrapper)
    expect(row(wrapper, 'Type').text()).toContain('Any')
    expect(row(wrapper, 'Tags').text()).toContain('Any')
  })

  it('holds the uploader and the uploaded-between window', async () => {
    const { wrapper } = await mountSheet({ uploadedByUserId: 'u1' })
    await open(wrapper)
    expect(wrapper.find('[data-test="uploader"]').attributes('data-value')).toBe('u1')
    expect(wrapper.find('[data-test="sheet-window"]').text()).toContain('Uploaded between')
  })

  it('keeps picks in the sheet until Show documents, then fetches once', async () => {
    const { wrapper, store } = await mountSheet()
    await open(wrapper)
    await kindChip(wrapper, 'Partner').trigger('click')
    await wrapper.find('[data-test="record-ContactPartnerPicker"]').trigger('click')
    await wrapper.find('[data-test="uploader"]').trigger('click')
    await row(wrapper, 'Type').trigger('click')
    await wrapper.find('[data-test="picker"]').trigger('click')
    expect(store.owner).toBeNull()
    expect(store.uploadedByUserId).toBeNull()
    expect(store.documentTypeIds).toEqual([])
    getMock.mockClear()

    const apply = wrapper.find('[data-test="sheet-apply"]')
    expect(apply.text()).toBe('Show documents')
    await apply.trigger('click')
    await flushPromises()

    expect(store.owner).toEqual({ kind: 'partner', id: 'x1' })
    expect(store.uploadedByUserId).toBe('u7')
    expect(store.documentTypeIds).toEqual(['t1'])
    expect(listCalls()).toHaveLength(1)
    expect(wrapper.find('[data-test="sheet"]').exists()).toBe(false)
  })

  it('applies no record for a kind left without one', async () => {
    const { wrapper, store } = await mountSheet()
    await open(wrapper)
    await kindChip(wrapper, 'Campaign').trigger('click')
    await wrapper.find('[data-test="sheet-apply"]').trigger('click')
    await flushPromises()
    expect(store.owner).toBeNull()
  })

  it('Clear all empties the sheet, leaving the search alone', async () => {
    const { wrapper, store } = await mountSheet({
      search: 'mou',
      owner: { kind: 'task', id: 't1' },
      documentTypeIds: ['t1'],
      tagIds: ['g1'],
      uploadedByUserId: 'u1',
      createdTo: '2026-11-30',
    })
    await open(wrapper)

    await wrapper.find('[data-test="sheet-clear"]').trigger('click')
    expect(wrapper.find('[data-test="sheet-record"]').exists()).toBe(false)
    await wrapper.find('[data-test="sheet-apply"]').trigger('click')
    await flushPromises()

    expect(store).toMatchObject({
      owner: null, documentTypeIds: [], tagIds: [], uploadedByUserId: null, createdTo: null, search: 'mou',
    })
  })
})
