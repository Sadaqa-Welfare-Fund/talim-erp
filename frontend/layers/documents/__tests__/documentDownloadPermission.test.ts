// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()` — which in this
// nuxt-environment sandbox never settles, hanging the whole file's
// `beforeAll` (see UserMenu.test.ts for the same fix). This component has
// nothing to do with auth; this just clears the runway so its own tests can
// mount at all.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

mockNuxtImport('useAppFormatters', () => () => ({
  formatDateTime: () => '12 Aug 2026',
  timeAgo: () => 'today',
  formatBytes: () => '1.2 MB',
}))

import DocumentDetailsDialog from '~~/layers/documents/components/DocumentDetailsDialog.vue'

/**
 * Download is a READ action, and this pins it because it has moved once already.
 *
 * `DownloadDocumentEndpoint` gates the content on `srm:documents.read`, and the
 * reason is recorded on the permission itself: "a document's bytes are the
 * document — being able to see that a signed MoU exists, and being able to read
 * it, are not usefully separable rights". Gating the control on manage withheld
 * nothing, since the reader can reach the route regardless and the image preview
 * already does exactly that; it only taught a boundary the server does not draw,
 * and left a PDF as a file name and a size for someone entitled to its contents.
 *
 * Edit and Delete stay manage-only, and are asserted here for the same reason:
 * the interesting property is that the three no longer move together.
 */
const PDF = {
  id: 'd1',
  title: 'Signed MoU',
  description: null,
  documentType: { id: 't1', name: 'MoU' },
  uploadedBy: { id: 'u1', name: 'Amina' },
  partner: { id: 'p1', name: 'Hilal Trust' },
  campaign: null,
  project: null,
  contact: null,
  task: null,
  // Not previewable, which is the case that matters: an image reader gets the
  // bytes from the preview regardless, so a PDF is where hiding the control
  // actually withheld something.
  originalFileName: 'signed-mou.pdf',
  contentType: 'application/pdf',
  sizeBytes: 1_200_000,
  tags: [],
  createdOnUtc: '2026-08-12T00:00:00Z',
  createdBy: 'u1',
  lastModifiedOnUtc: null,
  lastModifiedBy: null,
}

function mountDialog(canManage: boolean) {
  return mountSuspended(DocumentDetailsDialog, {
    props: { document: PDF as never, canManage, visible: true },
    global: {
      // Rendered inline so the footer and body are in the wrapper's own tree.
      stubs: {
        UModal: { template: '<div><slot name="body" /><slot name="footer" /></div>' },
        NuxtLink: { props: ['to'], template: '<a><slot /></a>' },
      },
    },
  })
}

const downloadLinks = (w: Awaited<ReturnType<typeof mountDialog>>) =>
  w.findAll('a').filter((a) => a.attributes('download') !== undefined)

describe('document download is gated on read, not manage', () => {
  it('offers download to a reader who cannot manage', async () => {
    const links = downloadLinks(await mountDialog(false))

    expect(links.length).toBeGreaterThan(0)
    expect(links.every((a) => a.attributes('download') === 'signed-mou.pdf')).toBe(true)
  })

  /**
   * The invariant, and the one that actually holds the line. The dialog carries
   * TWO download controls — one on the file card for a format with no preview,
   * one in the footer — and gating either on manage is the regression this pins.
   * Asserting only "a reader sees a download" passes while the footer is still
   * manage-only, because the card's would satisfy it on its own.
   */
  it('gives a reader exactly the download controls a manager gets', async () => {
    const forReader = downloadLinks(await mountDialog(false)).length
    const forManager = downloadLinks(await mountDialog(true)).length

    expect(forManager).toBeGreaterThan(1)
    expect(forReader).toBe(forManager)
  })

  it('withholds Edit and Delete from that same reader', async () => {
    const text = (await mountDialog(false)).text()

    expect(text).not.toContain('Edit')
    expect(text).not.toContain('Delete')
    expect(text).toContain('Download')
  })

  it('offers Edit and Delete to a manager', async () => {
    const text = (await mountDialog(true)).text()

    expect(text).toContain('Edit')
    expect(text).toContain('Delete')
  })
})
