// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { ref } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: vi.fn(), put: vi.fn(), del: vi.fn() }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))
mockNuxtImport('useAppConfirm', () => () => ({ require: vi.fn() }))
const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))

import DocumentsPanel from '~~/layers/documents/components/DocumentsPanel.vue'

const UPLOAD_STUB = { props: ['visible', 'ownerKind', 'ownerId', 'ownerName', 'saving'], template: '<div data-test="doc-upload" />' }
const EDIT_STUB = { props: ['visible', 'document', 'saving'], template: '<div data-test="doc-edit" />' }
const DETAILS_STUB = {
  props: ['visible', 'document', 'canManage', 'expandNoteId'],
  emits: ['edit', 'remove', 'update:visible'],
  template: '<div data-test="doc-details" />',
}

function docPage(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0, ...overrides }
}

const DOC_ROW = {
  id: 'd1',
  title: 'Signed agreement',
  description: null,
  documentType: { id: 'Agreement', name: 'Agreement' },
  contentType: 'application/pdf',
  originalFileName: 'agreement.pdf',
  sizeBytes: 204800,
  tags: [],
  notes: [{ id: 'n1', body: 'Signed on the call today.', author: { id: 'u2', name: 'Omar' }, createdOnUtc: '2026-09-02T10:00:00Z', tags: [] }],
  uploadedBy: { id: 'u1', name: 'Amina' },
  createdOnUtc: '2026-09-01T10:00:00Z',
}

async function mountPanel() {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(DocumentsPanel, {
    props: { ownerKind: 'partner', ownerId: 'p1', ownerName: 'Acme' },
    global: { stubs: { DocumentUploadModal: UPLOAD_STUB, DocumentEditModal: EDIT_STUB, DocumentDetailsDialog: DETAILS_STUB } },
  })
  await flushPromises()
  return wrapper
}

beforeEach(() => {
  screen.phone = false
  getMock.mockReset()
  getMock.mockImplementation((url: string) =>
    url === '/api/documents' ? Promise.resolve(docPage({ items: [DOC_ROW], totalCount: 1, totalPages: 1 })) : Promise.resolve({}),
  )
})

describe('DocumentsPanel', () => {
  it('renders on the AppDataTable adapter', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.find('.app-data-table').exists()).toBe(true)
  })

  it('renders a row with the document title, type, uploader and size', async () => {
    const wrapper = await mountPanel()
    const body = wrapper.find('tbody').text()
    expect(body).toContain('Signed agreement')
    expect(body).toContain('Agreement')
    expect(body).toContain('Amina')
  })

  /** The fixture is a PDF, so the row leads with the PDF file icon. */
  it('leads the row with the document thumb', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.find('tbody [data-test="document-thumb-file"]').attributes('src')).toBe('/file-icons/pdf.svg')
  })

  it('opens the details dialog on row click', async () => {
    const wrapper = await mountPanel()
    await wrapper.findAll('tbody tr')[0]!.trigger('click')
    const details = wrapper.findComponent(DETAILS_STUB)
    expect(details.exists()).toBe(true)
    expect(details.props('document')).toMatchObject({ id: 'd1' })
  })

  it('renders the empty state when there are no documents', async () => {
    getMock.mockImplementation((url: string) =>
      url === '/api/documents' ? Promise.resolve(docPage()) : Promise.resolve({}),
    )
    const wrapper = await mountPanel()
    expect(wrapper.text()).toContain('No documents yet')
  })

  it('has a Notes column and no Type column', async () => {
    const wrapper = await mountPanel()
    const headers = wrapper.findAll('thead th').map(th => th.text())
    expect(headers).toContain('Notes')
    expect(headers).not.toContain('Type')
    expect(wrapper.find('tbody').text()).toContain('Signed on the call today.')
  })

  it('lists cards on a phone, and a note line opens the dialog on that note', async () => {
    screen.phone = true
    const wrapper = await mountPanel()

    expect(wrapper.find('.app-data-table').exists()).toBe(false)
    expect(wrapper.findAll('[data-testid="document-card"]')).toHaveLength(1)

    await wrapper.find('[data-testid="document-card-note"]').trigger('click')
    const details = wrapper.findComponent(DETAILS_STUB)
    expect(details.props('document')).toMatchObject({ id: 'd1' })
    expect(details.props('expandNoteId')).toBe('n1')
  })
})
