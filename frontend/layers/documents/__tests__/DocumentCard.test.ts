/**
 * A document on a phone: one card with its thumb, title, what it is, a download, and up to two of the notes it
 * is attached to. Tapping the title opens the document; tapping a note line opens it on that note.
 */
import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'

import DocumentCard from '~~/layers/documents/components/DocumentCard.vue'
import { contentUrl } from '~~/layers/documents/constants/document-routes'
import type { Document, DocumentNote } from '~~/layers/documents/types/document'

const note = (id: string, body: string): DocumentNote => ({
  id,
  body,
  author: { id: 'u1', name: 'Ana Silva' },
  createdOnUtc: '2026-12-01T09:00:00Z',
  tags: [],
})

function doc(overrides: Partial<Document> = {}): Document {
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
    notes: [],
    createdOnUtc: '2026-12-01T09:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

const mountCard = (d: Document, showOwner = false) => mount(DocumentCard, { props: { document: d, showOwner } })

describe('DocumentCard', () => {
  it('names the document, its type and offers the download', () => {
    const w = mountCard(doc())

    expect(w.text()).toContain('Pump house quote')
    expect(w.text()).toContain('Quote')
    const download = w.find('a[download]')
    expect(download.attributes('href')).toBe(contentUrl('d1'))
    expect(download.attributes('download')).toBe('quote.pdf')
  })

  it('names the owner only when asked', () => {
    expect(mountCard(doc()).text()).not.toContain('Acme Relief')
    expect(mountCard(doc(), true).text()).toContain('Acme Relief')
  })

  it('shows two note lines and counts the rest', () => {
    const w = mountCard(doc({ notes: [note('n3', 'Third'), note('n2', 'Second'), note('n1', 'First')] }))

    const lines = w.findAll('[data-testid="document-card-note"]')
    expect(lines.map(l => l.text())).toEqual([expect.stringContaining('Third'), expect.stringContaining('Second')])
    expect(w.find('[data-testid="document-card-more-notes"]').text()).toBe('+1 notes')
  })

  it('shows no note lines when there are none', () => {
    const w = mountCard(doc())
    expect(w.find('[data-testid="document-card-note"]').exists()).toBe(false)
    expect(w.find('[data-testid="document-card-more-notes"]').exists()).toBe(false)
  })

  it('opens the document from the title, and on a note from its line', async () => {
    const w = mountCard(doc({ notes: [note('n2', 'Second'), note('n1', 'First')] }))

    await w.find('[data-testid="document-card-open"]').trigger('click')
    await w.findAll('[data-testid="document-card-note"]')[1]!.trigger('click')

    expect(w.emitted('open')).toEqual([[undefined], ['n1']])
  })
})
