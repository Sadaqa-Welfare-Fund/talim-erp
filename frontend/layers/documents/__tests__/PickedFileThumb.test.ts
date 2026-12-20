// @vitest-environment nuxt
/**
 * The thumb for a file picked on this device and not uploaded yet: an image
 * shows itself from a local object URL (released when the thumb goes); PDF,
 * Word and Excel show their file icon, read from the name when the browser
 * gave no type; anything else keeps the format glyph.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

import PickedFileThumb from '~~/layers/documents/components/PickedFileThumb.vue'

afterEach(() => vi.restoreAllMocks())

describe('PickedFileThumb', () => {
  it('shows a picked image from a local URL and releases it when it goes', async () => {
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:local-1')
    const revoke = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {})

    const wrapper = await mountSuspended(PickedFileThumb, {
      props: { file: new File(['x'], 'site.jpg', { type: 'image/jpeg' }) },
    })

    expect(wrapper.find('[data-test="document-thumb-image"]').attributes('src')).toBe('blob:local-1')
    wrapper.unmount()
    expect(revoke).toHaveBeenCalledWith('blob:local-1')
  })

  it('reads the format from the name when the browser gave no type', async () => {
    const wrapper = await mountSuspended(PickedFileThumb, { props: { file: new File(['x'], 'mou.pdf') } })

    expect(wrapper.find('[data-test="document-thumb-file"]').attributes('src')).toBe('/file-icons/pdf.svg')
  })

  it('shows the Excel icon for a spreadsheet', async () => {
    const wrapper = await mountSuspended(PickedFileThumb, { props: { file: new File(['x'], 'budget.xlsx') } })

    expect(wrapper.find('[data-test="document-thumb-file"]').attributes('src')).toBe('/file-icons/excel.svg')
  })

  it('keeps the glyph for a CSV', async () => {
    const wrapper = await mountSuspended(PickedFileThumb, { props: { file: new File(['x'], 'list.csv', { type: 'text/csv' }) } })

    expect(wrapper.find('img').exists()).toBe(false)
  })
})
