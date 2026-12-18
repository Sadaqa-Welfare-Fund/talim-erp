/**
 * Helpers the note attachments field leans on: a title seeded from the file name, the per-batch cap, and the
 * format presentation (icon, label, tone) for a stored document or a file just picked.
 */
import { describe, expect, it } from 'vitest'
import { MAX_FILES, titleFromFileName } from '~~/layers/documents/constants/document-file'
import { formatOf, formatOfPicked } from '~~/layers/documents/constants/document-format'
import { DOCUMENT_TITLE_MAX } from '~~/layers/documents/types/document'

describe('titleFromFileName', () => {
  it('drops only the last extension', () => {
    expect(titleFromFileName('Report.final.pdf')).toBe('Report.final')
  })

  it('keeps a dot-file whole', () => {
    expect(titleFromFileName('.env')).toBe('.env')
  })

  it('keeps a name without an extension', () => {
    expect(titleFromFileName('README')).toBe('README')
  })

  it('cuts a long name to the title limit', () => {
    const long = `${'a'.repeat(250)}.pdf`
    expect(titleFromFileName(long)).toHaveLength(DOCUMENT_TITLE_MAX)
  })
})

describe('MAX_FILES', () => {
  it('matches the backend cap of ten documents per note', () => {
    expect(MAX_FILES).toBe(10)
  })
})

describe('formatOf tone', () => {
  it.each([
    ['application/pdf', 'PDF', 'text-red-600 dark:text-red-400'],
    ['image/png', 'Image', 'text-amber-700 dark:text-amber-400'],
    ['application/vnd.openxmlformats-officedocument.wordprocessingml.document', 'Word document', 'text-sky-700 dark:text-sky-400'],
    ['application/vnd.openxmlformats-officedocument.spreadsheetml.sheet', 'Spreadsheet', 'text-green-700 dark:text-green-400'],
    ['text/csv', 'CSV', 'text-violet-700 dark:text-violet-400'],
    ['application/zip', 'File', 'text-surface-400'],
  ])('%s → %s in its tone', (contentType, label, tone) => {
    const format = formatOf(contentType)
    expect(format.label).toBe(label)
    expect(format.tone).toBe(tone)
  })
})

describe('formatOfPicked', () => {
  it('uses the browser type when there is one', () => {
    expect(formatOfPicked(new File(['x'], 'scan.bin', { type: 'application/pdf' })).label).toBe('PDF')
  })

  it.each([
    ['a.CSV', 'CSV'],
    ['photo.jpeg', 'Image'],
    ['photo.PNG', 'Image'],
    ['quote.pdf', 'PDF'],
    ['letter.docx', 'Word document'],
    ['budget.xlsx', 'Spreadsheet'],
    ['notes', 'File'],
  ])('falls back to the extension of %s when the type is empty', (name, label) => {
    expect(formatOfPicked(new File([], name)).label).toBe(label)
  })
})
