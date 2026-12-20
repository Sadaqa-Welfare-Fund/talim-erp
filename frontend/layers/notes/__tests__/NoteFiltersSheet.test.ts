// @vitest-environment nuxt
/**
 * The notes feed's filters on a phone: a square button in the bar, counting
 * what is set, opening a bottom sheet with every filter — the record (kind as
 * chips, then the record), Tags as a row opening a full-screen picker, the
 * author, and the written-between window. Picks stay in the sheet until Show
 * notes applies them with one fetch.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { flushPromises } from '@vue/test-utils'
import { defineComponent, h } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

const TAGS = [{ id: 'g1', name: 'Gaza' }, { id: 'g2', name: 'Winter' }]
mockNuxtImport('useCataloguesStore', () => () => ({
  ensureLoaded: vi.fn(),
  options: () => TAGS,
  optionsForFilter: () => TAGS,
  resolve: (_: string, id: string) => TAGS.find((o) => o.id === id)?.name ?? id,
}))

import NoteFiltersSheet from '~~/layers/notes/components/NoteFiltersSheet.vue'
import { useNotesListStore } from '~~/layers/notes/stores/useNotesListStore'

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

const PickerStub = defineComponent({
  name: 'PartnerFilterPicker',
  props: { open: Boolean, title: String, multiple: Boolean, modelValue: [String, Array, null] },
  emits: ['update:open', 'update:modelValue'],
  setup: (p) => () => p.open ? h('div', { 'data-test': 'picker', 'data-title': p.title }) : null,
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
    'data-test': 'author',
    'data-value': p.userId ?? '',
    onClick: () => emit('update:userId', 'u7'),
  }, p.label),
})

type Store = ReturnType<typeof useNotesListStore>
type Filters = Partial<Pick<Store, 'search' | 'owner' | 'tagIds' | 'authorUserId' | 'createdFrom' | 'createdTo'>>

async function mountSheet(filters: Filters = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = useNotesListStore()
  Object.assign(store, filters)
  const wrapper = await mountSuspended(NoteFiltersSheet, {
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

const trigger = (w: Wrapper) => w.find('[data-test="note-filters-phone-trigger"]')

async function open(w: Wrapper) {
  await trigger(w).trigger('click')
  await flushPromises()
  return w.find('[data-test="sheet"]')
}

const kindChip = (w: Wrapper, label: string) =>
  w.find('[data-test="sheet-kind"]').findAll('button').find((b) => b.text() === label)!

const tagsRow = (w: Wrapper) => w.find('[data-test="sheet-row"]')

const listCalls = () => (getMock.mock.calls as unknown as [string, Record<string, unknown>][])
  .filter(([path]) => path === '/api/notes')

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0 })
})

describe('NoteFiltersSheet trigger', () => {
  it('is an icon button named Filters when nothing is set', async () => {
    const { wrapper } = await mountSheet()
    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters')
    expect(wrapper.find('[data-test="note-filters-phone-count"]').exists()).toBe(false)
  })

  it('counts the record, tags, author and window, since the phone bar shows none of them', async () => {
    const { wrapper } = await mountSheet({
      owner: { kind: 'project', id: 'pr1' }, tagIds: ['g1', 'g2'], authorUserId: 'u1', createdFrom: '2026-01-01',
    })
    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters, 4 active')
    expect(wrapper.find('[data-test="note-filters-phone-count"]').text()).toBe('4')
  })

  it('opens a bottom sheet', async () => {
    const { wrapper } = await mountSheet()
    const sheet = await open(wrapper)
    expect(sheet.attributes('data-side')).toBe('bottom')
    expect(sheet.find('h2').text()).toBe('Filters')
  })
})

describe('NoteFiltersSheet draft', () => {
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

  it('names the picked tags on their row and opens it in the full-screen picker', async () => {
    const { wrapper } = await mountSheet({ tagIds: ['g1', 'g2'] })
    await open(wrapper)
    expect(tagsRow(wrapper).text()).toContain('Gaza, Winter')

    await tagsRow(wrapper).trigger('click')
    expect(wrapper.find('[data-test="picker"]').attributes('data-title')).toBe('Tags')
  })

  it('holds the author and the written-between window', async () => {
    const { wrapper } = await mountSheet({ authorUserId: 'u1' })
    await open(wrapper)
    expect(wrapper.find('[data-test="author"]').attributes('data-value')).toBe('u1')
    expect(wrapper.find('[data-test="sheet-window"]').text()).toContain('Written between')
  })

  it('keeps picks in the sheet until Show notes, then fetches once', async () => {
    const { wrapper, store } = await mountSheet()
    await open(wrapper)
    await kindChip(wrapper, 'Partner').trigger('click')
    await wrapper.find('[data-test="record-ContactPartnerPicker"]').trigger('click')
    await wrapper.find('[data-test="author"]').trigger('click')
    expect(store.owner).toBeNull()
    expect(store.authorUserId).toBeNull()
    getMock.mockClear()

    const apply = wrapper.find('[data-test="sheet-apply"]')
    expect(apply.text()).toBe('Show notes')
    await apply.trigger('click')
    await flushPromises()

    expect(store.owner).toEqual({ kind: 'partner', id: 'x1' })
    expect(store.authorUserId).toBe('u7')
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
      search: 'pump', owner: { kind: 'task', id: 't1' }, tagIds: ['g1'], authorUserId: 'u1', createdTo: '2026-11-30',
    })
    await open(wrapper)

    await wrapper.find('[data-test="sheet-clear"]').trigger('click')
    expect(wrapper.find('[data-test="sheet-record"]').exists()).toBe(false)
    await wrapper.find('[data-test="sheet-apply"]').trigger('click')
    await flushPromises()

    expect(store).toMatchObject({ owner: null, tagIds: [], authorUserId: null, createdTo: null, search: 'pump' })
  })
})
