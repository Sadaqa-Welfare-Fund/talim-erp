/**
 * The Notes column of the document tables: one line per note the document is attached to — who wrote it, when,
 * and the start of what it says, the whole body on hover.
 */
import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'

import DocumentNotesCell from '~~/layers/documents/components/DocumentNotesCell.vue'
import type { DocumentNote } from '~~/layers/documents/types/document'

const note = (id: string, body: string, author = 'Ana Silva'): DocumentNote => ({
  id,
  body,
  author: { id: 'u1', name: author },
  createdOnUtc: '2026-12-01T09:00:00Z',
  tags: [],
})

describe('DocumentNotesCell', () => {
  it('shows a dash when no note carries the document', () => {
    const w = mount(DocumentNotesCell, { props: { notes: [] } })
    expect(w.text()).toBe('—')
    expect(w.findAll('[data-testid="document-note-line"]')).toHaveLength(0)
  })

  it('renders one line per note, in the order given, with author and body', () => {
    const w = mount(DocumentNotesCell, {
      props: { notes: [note('n2', 'Quote approved by the board.', 'Omar Haddad'), note('n1', 'Photo of the pump house.')] },
    })

    const lines = w.findAll('[data-testid="document-note-line"]')
    expect(lines).toHaveLength(2)
    expect(lines[0]!.text()).toContain('Omar Haddad')
    expect(lines[0]!.text()).toContain('Quote approved by the board.')
    expect(lines[1]!.text()).toContain('Ana Silva')
  })

  it('carries the full body on the tooltip', () => {
    const long = 'A'.repeat(300)
    const w = mount(DocumentNotesCell, { props: { notes: [note('n1', long)] } })

    const tooltip = w.findComponent({ name: 'UTooltip' })
    expect(tooltip.props('text')).toBe(long)
  })
})
