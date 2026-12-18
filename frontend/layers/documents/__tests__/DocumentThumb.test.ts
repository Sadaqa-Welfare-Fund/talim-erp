// @vitest-environment nuxt
/**
 * The square at the start of a document row. An image shows itself; a PDF,
 * Word or Excel file shows that format's file icon; anything else (CSV) keeps
 * the format glyph in its tone. A broken image falls back to the glyph.
 */
import { describe, expect, it } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

import DocumentThumb from '~~/layers/documents/components/DocumentThumb.vue'

const WORD = 'application/vnd.openxmlformats-officedocument.wordprocessingml.document'
const EXCEL = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'

function mountThumb(contentType: string, size?: 'xs' | 'sm' | 'fill') {
  return mountSuspended(DocumentThumb, { props: { document: { id: 'd1', contentType }, size } })
}

describe('DocumentThumb', () => {
  it('shows the image itself for an image', async () => {
    const img = (await mountThumb('image/png')).find('img')

    expect(img.attributes('src')).toBe('/api/proxy/api/documents/d1/content')
    expect(img.attributes('data-test')).toBe('document-thumb-image')
  })

  it.each([
    ['application/pdf', '/file-icons/pdf.svg'],
    [WORD, '/file-icons/word.svg'],
    [EXCEL, '/file-icons/excel.svg'],
  ])('shows the file icon for %s', async (type, src) => {
    const img = (await mountThumb(type)).find('img')

    expect(img.attributes('src')).toBe(src)
    expect(img.attributes('data-test')).toBe('document-thumb-file')
  })

  it('keeps the format glyph for a format with no file icon', async () => {
    const wrapper = await mountThumb('text/csv')

    expect(wrapper.find('img').exists()).toBe(false)
  })

  it('falls back to the glyph when the image fails to load', async () => {
    const wrapper = await mountThumb('image/jpeg')

    await wrapper.find('img').trigger('error')

    expect(wrapper.find('img').exists()).toBe(false)
  })

  /** A chip in a line of text takes a 16px mark, with no tile behind it. */
  it('draws a 16px mark at the xs size', async () => {
    const wrapper = await mountThumb('application/pdf', 'xs')

    expect(wrapper.find('[data-test="document-thumb"]').classes()).toContain('size-4')
  })

  /** A picker tile sizes the thumb itself; the thumb fills it. */
  it('fills its container at the fill size', async () => {
    const wrapper = await mountThumb('image/png', 'fill')

    expect(wrapper.find('[data-test="document-thumb"]').classes()).toEqual(expect.arrayContaining(['h-full', 'w-full']))
  })
})
