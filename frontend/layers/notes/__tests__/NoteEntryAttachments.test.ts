// @vitest-environment nuxt
/**
 * A note's attachments, as its entry shows them: one chip per document in the order they were attached, each
 * with its own download, the chip body opening the attachment dialog. On a phone the chips stack full width
 * and drop the paperclip and the size.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { computed, defineComponent, h, ref } from 'vue'

const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: () => true,
  id: computed(() => 'u-me'),
  displayName: computed(() => 'Ana Silva'),
}))

import NoteEntry from '~~/layers/notes/components/NoteEntry.vue'
import { contentUrl } from '~~/layers/documents/constants/document-routes'
import type { Note, NoteAttachment } from '~~/layers/notes/types/note'

const attachment = (id: string, title: string, overrides: Partial<NoteAttachment> = {}): NoteAttachment => ({
  id,
  title,
  originalFileName: `${id}.pdf`,
  contentType: 'application/pdf',
  sizeBytes: 2048,
  documentType: { id: 'dt-1', name: 'Quote' },
  ...overrides,
})

function note(overrides: Partial<Note> = {}): Note {
  return {
    id: 'n1',
    body: 'Photo of the pump house and the quote.',
    author: { id: 'u-me', name: 'Ana Silva' },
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
    createdOnUtc: '2026-12-01T09:00:00Z',
    createdBy: null,
    ...overrides,
  }
}

/** Stands in for the dialog so the test reads what it was opened with. */
const DialogStub = defineComponent({
  name: 'NoteAttachmentDialog',
  props: { open: Boolean, attachment: { type: Object, default: null } },
  setup: (props) => () => props.open ? h('div', { 'data-testid': 'attachment-dialog' }, props.attachment?.title) : null,
})

const mountEntry = (n: Note) => mountSuspended(NoteEntry, {
  props: { note: n },
  global: { stubs: { NoteAttachmentDialog: DialogStub } },
})

beforeEach(() => { screen.phone = false })

describe('a note entry shows its attachments', () => {
  it('renders no attachment row when the note has none', async () => {
    const w = await mountEntry(note())
    expect(w.find('[data-testid="note-attachments"]').exists()).toBe(false)
  })

  it('renders one chip per attachment, in order, each with its download', async () => {
    const w = await mountEntry(note({ documents: [attachment('d-2', 'Quote'), attachment('d-1', 'Photo')] }))

    const chips = w.findAll('[data-testid="note-attachment"]')
    expect(chips.map(c => c.find('[data-testid="note-attachment-title"]').text())).toEqual(['Quote', 'Photo'])
    const download = chips[0]!.find('a')
    expect(download.attributes('href')).toBe(contentUrl('d-2'))
    expect(download.attributes('download')).toBe('d-2.pdf')
  })

  it('shows the size and the paperclip on desktop', async () => {
    const w = await mountEntry(note({ documents: [attachment('d-1', 'Quote')] }))

    expect(w.find('[data-testid="note-attachments"]').text()).toContain('2 KB')
    expect(w.find('[data-testid="note-attachments-clip"]').exists()).toBe(true)
  })

  it('opens the dialog for the chip that was clicked', async () => {
    const w = await mountEntry(note({ documents: [attachment('d-2', 'Quote'), attachment('d-1', 'Photo')] }))

    await w.findAll('[data-testid="note-attachment-open"]')[1]!.trigger('click')

    expect(w.find('[data-testid="attachment-dialog"]').text()).toBe('Photo')
  })

  it('on a phone drops the size and the paperclip', async () => {
    screen.phone = true
    const w = await mountEntry(note({ documents: [attachment('d-1', 'Quote')] }))

    expect(w.find('[data-testid="note-attachments"]').text()).not.toContain('2 KB')
    expect(w.find('[data-testid="note-attachments-clip"]').exists()).toBe(false)
  })

  /** A PDF chip leads with the PDF mark, 16px, inside the line of text. */
  it('leads each chip with the file thumb', async () => {
    const w = await mountEntry(note({ documents: [attachment('d-2', 'Quote')] }))

    const thumb = w.find('[data-testid="note-attachment"] [data-test="document-thumb"]')
    expect(thumb.classes()).toContain('size-4')
    expect(thumb.find('img').attributes('src')).toBe('/file-icons/pdf.svg')
  })
})
