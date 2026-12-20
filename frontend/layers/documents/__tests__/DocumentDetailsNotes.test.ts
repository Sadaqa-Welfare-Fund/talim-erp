/**
 * "On notes" in the document details dialog: every note the document is attached to, each expandable to its
 * full text and tags. A single note opens expanded; arriving from a note line expands that note only.
 */
import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import { defineComponent, h } from 'vue'

import DocumentDetailsDialog from '~~/layers/documents/components/DocumentDetailsDialog.vue'
import type { Document, DocumentNote } from '~~/layers/documents/types/document'

const Passthrough = defineComponent({ setup: (_, { slots }) => () => h('div', slots.body?.()) })
const stubs = { UModal: Passthrough, UButton: true, UIcon: true, NuxtLink: true, DocumentPreview: true }

const note = (id: string, body: string, tags: DocumentNote['tags'] = []): DocumentNote => ({
  id,
  body,
  author: { id: 'u1', name: 'Ana Silva' },
  createdOnUtc: '2026-12-01T09:00:00Z',
  tags,
})

function doc(notes: DocumentNote[]): Document {
  return {
    id: 'd1',
    title: 'Pump house quote',
    description: null,
    documentType: { id: 'dt-1', name: 'Quote' },
    uploadedBy: { id: 'u1', name: 'Ana Silva' },
    partner: { id: 'p1', name: 'Acme Relief' },
    campaign: null,
    project: null,
    contact: null,
    task: null,
    originalFileName: 'quote.pdf',
    contentType: 'application/pdf',
    sizeBytes: 2048,
    tags: [],
    notes,
    createdOnUtc: '2026-12-01T09:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
  }
}

const mountDialog = (notes: DocumentNote[], expandNoteId?: string) =>
  mount(DocumentDetailsDialog, { props: { visible: true, document: doc(notes), expandNoteId }, global: { stubs } })

const openIds = (w: ReturnType<typeof mountDialog>) =>
  w.findAll('[data-testid="document-note-item"]').filter(i => (i.element as HTMLDetailsElement).open).map(i => i.attributes('data-note-id'))

describe('the document dialog lists its notes', () => {
  it('has no notes section when no note carries it', () => {
    expect(mountDialog([]).find('[data-testid="document-notes"]').exists()).toBe(false)
  })

  it('opens a single note expanded, with its full body and tags', () => {
    const w = mountDialog([note('n1', 'Line one\nLine two', [{ id: 't1', name: 'Urgent', code: null }])])

    expect(openIds(w)).toEqual(['n1'])
    const item = w.find('[data-testid="document-note-item"]')
    expect(item.text()).toContain('Line two')
    expect(item.text()).toContain('Urgent')
  })

  it('keeps several notes collapsed by default', () => {
    expect(openIds(mountDialog([note('n2', 'Second'), note('n1', 'First')]))).toEqual([])
  })

  it('expands only the note it was opened on', () => {
    expect(openIds(mountDialog([note('n2', 'Second'), note('n1', 'First')], 'n1'))).toEqual(['n1'])
  })
})
