import { describe, expect, it } from 'vitest'
import {
  ACCEPTED_EXTENSIONS,
  MAX_FILE_BYTES,
  validateFile,
} from '~~/layers/documents/constants/document-file'

/** A File of a given size without allocating the bytes. */
function fileOf(name: string, size: number): File {
  const f = new File(['x'], name)
  Object.defineProperty(f, 'size', { value: size })
  return f
}

const OK_SIZE = 1024

describe('validateFile — extensions', () => {
  it('accepts every extension the server can sniff a format for', () => {
    for (const ext of ACCEPTED_EXTENSIONS) {
      expect(validateFile(fileOf(`report${ext}`, OK_SIZE))).toBeNull()
    }
  })

  it('accepts an uppercase extension', () => {
    // A file off a Windows share is as likely to be .PDF as .pdf.
    expect(validateFile(fileOf('REPORT.PDF', OK_SIZE))).toBeNull()
  })

  it('refuses an extension the server has no sniffer for', () => {
    expect(validateFile(fileOf('archive.zip', OK_SIZE))).toMatch(/not accepted/i)
  })

  it('refuses a file with no extension at all', () => {
    // The server needs one for DOCX, XLSX and CSV: their bytes alone are
    // ambiguous — a ZIP signature is DOCX or XLSX only WITH the extension.
    expect(validateFile(fileOf('README', OK_SIZE))).toMatch(/no extension/i)
  })

  it('treats a leading dot as no extension rather than as the extension', () => {
    expect(validateFile(fileOf('.pdf', OK_SIZE))).toMatch(/no extension/i)
  })

  it('reads the LAST dot, so a compound name still resolves', () => {
    expect(validateFile(fileOf('mou.v2.final.pdf', OK_SIZE))).toBeNull()
  })

  it('does NOT know whether the bytes match the name', () => {
    // A ZIP renamed to .pdf passes here and is refused by the server, which
    // reads the bytes. That is correct: the browser cannot see inside the file,
    // so this check is convenience and the server is the authority.
    expect(validateFile(fileOf('actually-a-zip.pdf', OK_SIZE))).toBeNull()
  })
})

describe('validateFile — size', () => {
  it('accepts a file at the ceiling this client enforces', () => {
    expect(validateFile(fileOf('big.pdf', MAX_FILE_BYTES))).toBeNull()
  })

  it('refuses one byte over', () => {
    expect(validateFile(fileOf('big.pdf', MAX_FILE_BYTES + 1))).toMatch(/larger than/i)
  })

  it('leaves headroom below the gateway limit for the multipart envelope', () => {
    // THE bug this constant exists to avoid. The gateway's 10 MB covers the whole
    // request body, envelope included, so a file at exactly 10 MB is already over
    // it — and the caller only finds out after the entire upload. The reference
    // implementation checks the raw limit and has precisely that hole.
    const GATEWAY_LIMIT = 10 * 1024 * 1024
    expect(MAX_FILE_BYTES).toBeLessThan(GATEWAY_LIMIT)
    expect(validateFile(fileOf('exactly-ten.pdf', GATEWAY_LIMIT))).toMatch(/larger than/i)
  })

  it('refuses an empty file', () => {
    expect(validateFile(fileOf('empty.pdf', 0))).toMatch(/empty/i)
  })
})
