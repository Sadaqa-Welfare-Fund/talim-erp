// @vitest-environment nuxt
/**
 * The documents page. On a desktop: a grid of figures, a bar with the search,
 * the type and the Filters popover (record, tags, uploader, window), and a
 * paged table. On a phone, the shape the other lists take: the figures scroll sideways, the bar
 * keeps the search and one Filters button (`DocumentFiltersSheet`), Upload is
 * the "+" in the topbar, and the table gives way to a list that grows with
 * Load more.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia, type Pinia } from 'pinia'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {}, handleAuthFailure: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('navigateTo', () => vi.fn())
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))
const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))

import DocumentsPage from '~~/layers/documents/pages/documents/index.vue'
import { useDocumentsListStore } from '~~/layers/documents/stores/useDocumentsListStore'

const doc = (id: string) => ({
  id,
  title: `Doc ${id}`,
  description: null,
  documentType: { id: 't1', name: 'Contract' },
  uploadedBy: { id: 'u2', name: 'Amina Yusuf' },
  partner: { id: 'p1', name: 'Sahel Water Trust' },
  campaign: null,
  project: null,
  contact: null,
  task: null,
  originalFileName: `${id}.pdf`,
  contentType: 'application/pdf',
  sizeBytes: 2048,
  tags: [],
  notes: id === 'd0'
    ? [{ id: 'n1', body: 'Signed on the call today.', author: { id: 'u3', name: 'Omar Haddad' }, createdOnUtc: '2026-11-30T10:00:00Z', tags: [] }]
    : [],
  createdOnUtc: '2026-11-30T09:00:00Z',
  createdBy: null,
  lastModifiedOnUtc: null,
  lastModifiedBy: null,
})

const STATS = {
  total: 25,
  deleted: 0,
  totalSizeBytes: 51200,
  byType: [],
  byContentType: [],
  byOwnerKind: [
    { id: 'Partner', name: 'Partner', count: 25 },
    { id: 'Campaign', name: 'Campaign', count: 0 },
    { id: 'Project', name: 'Project', count: 0 },
    { id: 'Contact', name: 'Contact', count: 0 },
    { id: 'Task', name: 'Task', count: 0 },
  ],
}

function serve(pages: Record<number, unknown[]>, totalCount: number, pageSize = 10) {
  getMock.mockImplementation((u: string, params: Record<string, unknown> = {}) => {
    if (u.endsWith('/statistics')) return Promise.resolve(STATS)
    if (u !== '/api/documents') return Promise.resolve({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
    const n = Number(params.pageNumber ?? 1)
    return Promise.resolve({ items: pages[n] ?? [], page: n, pageSize, totalCount, totalPages: Math.ceil(totalCount / pageSize) })
  })
}

const docs = (n: number, from = 0) => Array.from({ length: n }, (_, i) => doc(`d${from + i}`))

beforeEach(() => {
  screen.phone = false
  getMock.mockReset()
  serve({ 1: docs(10), 2: docs(10, 10), 3: docs(5, 20) }, 25)
})

afterEach(() => {
  Object.assign(useDocumentsListStore(useNuxtApp().$pinia as Pinia), {
    search: '', owner: null, uploadedByUserId: null, createdFrom: null, createdTo: null,
    documentTypeIds: [], tagIds: [], pageNumber: 1, pageSize: 20,
  })
})

async function mountList() {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(DocumentsPage)
  await flushPromises()
  return wrapper
}

describe('documents list on a desktop', () => {
  it('has a Notes column after the record and no Type column', async () => {
    const wrapper = await mountList()
    const headers = wrapper.findAll('thead th').map(th => th.text()).filter(Boolean)
    expect(headers.slice(0, 3)).toEqual(['Document', 'Related to', 'Notes'])
    expect(headers).not.toContain('Type')
    expect(wrapper.find('tbody').text()).toContain('Signed on the call today.')
  })

  it('lays the figures out as a grid', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="documents-stats"]').attributes('data-layout')).toBe('grid')
  })

  it('holds only the search, the type and the Filters popover in the bar', async () => {
    const wrapper = await mountList()
    const bar = wrapper.find('[data-testid="documents-filter-bar"]')
    expect(bar.find('[data-test="document-filters-phone-trigger"]').exists()).toBe(false)
    expect(bar.text()).toContain('Any type')
    expect(bar.text()).toContain('Filters')
    // The record and the tags moved into the popover, closed here.
    expect(bar.text()).not.toContain('Any record')
    expect(bar.text()).not.toContain('Tags')
  })

  /** The fixture's documents are PDFs, so each row leads with the PDF file icon. */
  it('leads each row with the document thumb', async () => {
    const wrapper = await mountList()
    const icons = wrapper.findAll('tbody [data-test="document-thumb-file"]')
    expect(icons).toHaveLength(10)
    expect(icons[0]!.attributes('src')).toBe('/file-icons/pdf.svg')
  })

  it('shows the table, not the phone list', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="documents-phone-row"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="documents-load-more"]').exists()).toBe(false)
  })
})

describe('documents list on a phone', () => {
  beforeEach(() => { screen.phone = true })

  it('turns the figures into a carousel', async () => {
    const wrapper = await mountList()
    const stats = wrapper.find('[data-testid="documents-stats"]')
    expect(stats.attributes('data-layout')).toBe('carousel')
    expect(stats.attributes('aria-label')).toBe('Document figures')
  })

  it('holds only the search and the filters button in the bar', async () => {
    const wrapper = await mountList()
    const bar = wrapper.find('[data-testid="documents-filter-bar"]')
    expect(bar.find('[data-test="document-filters-phone-trigger"]').exists()).toBe(true)
    expect(bar.text()).not.toContain('Filters')
    expect(bar.text()).not.toContain('Any record')
  })

  it('lists each document with its type, record, uploader and a download', async () => {
    const wrapper = await mountList()
    const rows = wrapper.findAll('[data-testid="documents-phone-row"]')
    expect(rows).toHaveLength(10)
    const first = rows[0]!
    expect(first.text()).toContain('Doc d0')
    expect(first.text()).toContain('Contract')
    expect(first.text()).toContain('Sahel Water Trust')
    expect(first.text()).toContain('Amina Yusuf')
    expect(first.find('a[download="d0.pdf"]').exists()).toBe(true)
  })

  it('opens the details from the row', async () => {
    const wrapper = await mountList()
    await wrapper.find('[data-testid="document-card-open"]').trigger('click')
    await flushPromises()
    expect(wrapper.findComponent({ name: 'DocumentDetailsDialog' }).exists()).toBe(true)
  })

  it('opens the details on the note whose line was tapped', async () => {
    const wrapper = await mountList()
    await wrapper.find('[data-testid="document-card-note"]').trigger('click')
    await flushPromises()
    const dialog = wrapper.findComponent({ name: 'DocumentDetailsDialog' })
    expect(dialog.props('document')).toMatchObject({ id: 'd0' })
    expect(dialog.props('expandNoteId')).toBe('n1')
  })

  it('loads the next page under the documents already shown', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="documents-phone-count"]').text()).toBe('Showing 10 of 25 documents')

    await wrapper.find('[data-testid="documents-load-more"]').trigger('click')
    await flushPromises()

    expect(wrapper.findAll('[data-testid="documents-phone-row"]')).toHaveLength(20)
    expect(wrapper.find('[data-testid="documents-phone-count"]').text()).toBe('Showing 20 of 25 documents')
  })

  it('stops offering more on the last page', async () => {
    serve({ 1: docs(3) }, 3)
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="documents-load-more"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="documents-phone-count"]').text()).toBe('Showing 3 of 3 documents')
  })

  it('starts from the first page, whatever the desktop pager left', async () => {
    // The page reads the Nuxt app's pinia, not a test one.
    useDocumentsListStore(useNuxtApp().$pinia as Pinia).pageNumber = 2
    await mountSuspended(DocumentsPage)
    await flushPromises()
    const firstList = getMock.mock.calls.find(([u]) => u === '/api/documents')!
    expect(firstList[1]).toMatchObject({ pageNumber: 1 })
  })
})

describe('documents list Upload action', () => {
  function topbarDock() {
    const el = document.createElement('div')
    el.id = 'app-topbar-actions'
    document.body.appendChild(el)
    return el
  }
  afterEach(() => document.getElementById('app-topbar-actions')?.remove())

  it('is a + in the topbar on a phone', async () => {
    screen.phone = true
    const dock = topbarDock()
    const wrapper = await mountList()
    expect(dock.querySelector('[aria-label="Upload document"]')).not.toBeNull()
    expect(wrapper.text()).not.toContain('Upload Document')
    wrapper.unmount()
  })

  it('stays a labelled button in the page on a desktop', async () => {
    const dock = topbarDock()
    const wrapper = await mountList()
    expect(dock.children).toHaveLength(0)
    expect(wrapper.text()).toContain('Upload Document')
    wrapper.unmount()
  })
})
