// @vitest-environment nuxt
/**
 * The upload form names the picked file with its thumb: the PDF, Word or Excel
 * icon, or the picked image itself, in place of a bare tick.
 */
import { describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { ref } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: vi.fn().mockResolvedValue({ items: [], totalCount: 0 }), post: vi.fn() }))
mockNuxtImport('useAppToast', () => () => ({ success: vi.fn(), error: vi.fn() }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: ref('u1'), displayName: ref('Ana Silva') }))
mockNuxtImport('useMediaQuery', () => () => ref(false))

import DocumentUploadModal from '~~/layers/documents/components/DocumentUploadModal.vue'
import { ModalStub } from '~~/tests/helpers/modal-stub'

async function pick(file: File) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const w = await mountSuspended(DocumentUploadModal, {
    props: { visible: true, ownerKind: 'partner', ownerId: 'p1', ownerName: 'Acme' },
    global: { plugins: [pinia], stubs: { UModal: ModalStub } },
  })
  const input = w.find('input[type="file"]')
  Object.defineProperty(input.element, 'files', { value: [file] })
  await input.trigger('change')
  await flushPromises()
  return w
}

describe('DocumentUploadModal picked file', () => {
  it('shows the PDF icon beside a picked PDF', async () => {
    const w = await pick(new File(['x'], 'mou.pdf', { type: 'application/pdf' }))

    expect(w.find('[data-test="document-thumb-file"]').attributes('src')).toBe('/file-icons/pdf.svg')
    expect(w.text()).toContain('mou.pdf')
  })
})
