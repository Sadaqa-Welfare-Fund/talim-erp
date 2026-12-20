// @vitest-environment nuxt
/**
 * The preview shared by the document dialog and the note attachment dialog: an image renders inline from the
 * content URL, and falls back to the file card when it fails to load; every other format shows the card.
 */
import { describe, expect, it } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

import DocumentPreview from '~~/layers/documents/components/DocumentPreview.vue'
import { contentUrl } from '~~/layers/documents/constants/document-routes'

const base = { id: 'd1', title: 'Pump house', originalFileName: 'pump.png', sizeBytes: 2048 }

describe('DocumentPreview', () => {
  it('renders an image inline from the content url', async () => {
    const w = await mountSuspended(DocumentPreview, { props: { document: { ...base, contentType: 'image/png' } } })

    const img = w.find('img')
    expect(img.attributes('src')).toBe(contentUrl('d1'))
    expect(img.attributes('alt')).toBe('Pump house')
    expect(w.find('[data-testid="document-preview-card"]').exists()).toBe(false)
  })

  it('falls back to the file card when the image fails to load', async () => {
    const w = await mountSuspended(DocumentPreview, { props: { document: { ...base, contentType: 'image/png' } } })

    await w.find('img').trigger('error')

    expect(w.find('img').exists()).toBe(false)
    const card = w.find('[data-testid="document-preview-card"]')
    expect(card.text()).toContain('This file could not be loaded.')
  })

  it('shows the file card with a download for a PDF', async () => {
    const w = await mountSuspended(DocumentPreview, {
      props: { document: { ...base, originalFileName: 'quote.pdf', contentType: 'application/pdf' } },
    })

    expect(w.find('[data-testid="document-preview-image"]').exists()).toBe(false)
    const card = w.find('[data-testid="document-preview-card"]')
    expect(card.text()).toContain('quote.pdf')
    expect(card.text()).toContain('No preview for this format.')
    const download = card.find('a')
    expect(download.attributes('href')).toBe(contentUrl('d1'))
    expect(download.attributes('download')).toBe('quote.pdf')
  })

  /** The card leads with the format's file icon, the mark people know a PDF by. */
  it('leads the file card with the PDF icon', async () => {
    const w = await mountSuspended(DocumentPreview, {
      props: { document: { ...base, originalFileName: 'quote.pdf', contentType: 'application/pdf' } },
    })

    const icon = w.find('[data-testid="document-preview-card"] [data-test="document-thumb-file"]')
    expect(icon.attributes('src')).toBe('/file-icons/pdf.svg')
  })
})
