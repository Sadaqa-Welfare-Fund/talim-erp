/**
 * Uploading a batch one file at a time against one owner. A refused file is recorded against its position and
 * the next still goes up; the helper never throws.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { ref } from 'vue'

const postMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: vi.fn(), post: postMock, del: vi.fn() }))

import {
  type DocumentUploadStatus,
  uploadEach,
  uploadFailureReason,
  uploadSummary,
} from '~~/layers/documents/constants/document-upload'

const file = (name: string) => new File(['x'], name, { type: 'application/pdf' })

beforeEach(() => {
  postMock.mockReset()
})

describe('uploadEach', () => {
  it('uploads each file in order, keeps the refused one by index and never throws', async () => {
    postMock
      .mockResolvedValueOnce({ id: 'd-1' })
      .mockRejectedValueOnce({ data: { errors: { file: ['Too big'] } } })
      .mockResolvedValueOnce({ id: 'd-3' })
    const statuses = ref<DocumentUploadStatus[]>([])

    const outcome = await uploadEach(
      {
        files: [{ file: file('a.pdf'), title: ' A ' }, { file: file('b.pdf'), title: 'B' }, { file: file('c.pdf'), title: 'C' }],
        documentTypeId: 'dt-1',
        description: null,
      },
      { field: 'partnerId', id: 'p1' },
      statuses,
    )

    expect(outcome.uploaded.map(d => d.id)).toEqual(['d-1', 'd-3'])
    expect(outcome.failed).toEqual([{ index: 1, error: 'Too big' }])
    expect(statuses.value.map(s => s.state)).toEqual(['done', 'failed', 'done'])
    expect(statuses.value[1]!.error).toBe('Too big')
  })

  it('posts multipart with file, trimmed title, type and the one owner field, soft on 403', async () => {
    postMock.mockResolvedValue({ id: 'd-1' })

    await uploadEach(
      { files: [{ file: file('a.pdf'), title: ' Pump ' }], documentTypeId: 'dt-1', description: null },
      { field: 'partnerId', id: 'p1' },
      ref([]),
    )

    const [route, body, options] = postMock.mock.calls[0]!
    expect(route).toBe('/api/documents')
    const form = body as FormData
    expect((form.get('file') as File).name).toBe('a.pdf')
    expect(form.get('title')).toBe('Pump')
    expect(form.get('documentTypeId')).toBe('dt-1')
    expect(form.get('partnerId')).toBe('p1')
    expect(form.has('description')).toBe(false)
    expect(options).toMatchObject({ forbidden: 'soft' })
  })
})

describe('uploadFailureReason', () => {
  it('prefers the first field error', () => {
    expect(uploadFailureReason({ data: { detail: 'boiler', errors: { title: ['Required'] } } })).toBe('Required')
  })

  it('falls back to detail, then title, then the message', () => {
    expect(uploadFailureReason({ data: { detail: 'Gone', title: 'Not Found' } })).toBe('Gone')
    expect(uploadFailureReason({ data: { title: 'Not Found' } })).toBe('Not Found')
    expect(uploadFailureReason(new Error('offline'))).toBe('offline')
    expect(uploadFailureReason(undefined)).toBe('Failed to upload the document')
  })
})

describe('uploadSummary', () => {
  const doc = { id: 'd' } as never

  it('all uploaded closes', () => {
    expect(uploadSummary({ uploaded: [doc, doc], failed: [] })).toMatchObject({ severity: 'success', summary: '2 documents uploaded', closes: true })
  })

  it('none uploaded is an error with the single reason', () => {
    expect(uploadSummary({ uploaded: [], failed: [{ index: 0, error: 'Too big' }] }))
      .toMatchObject({ severity: 'error', summary: 'No documents uploaded', detail: 'Too big', closes: false })
  })

  it('some uploaded warns', () => {
    expect(uploadSummary({ uploaded: [doc], failed: [{ index: 1, error: 'x' }] }))
      .toMatchObject({ severity: 'warn', summary: '1 of 2 documents uploaded', closes: false })
  })
})
