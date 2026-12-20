import { DOCUMENT_TITLE_MAX } from '../types/document'

/**
 * Client-side file checks, run before an upload leaves the browser.
 *
 * WHY CHECK AT ALL, when the server refuses correctly? Because it refuses at the
 * END. The limit is applied to the request body as it streams, so a caller who
 * picks an oversized file waits for the whole upload before being told no. The
 * browser can say it instantly.
 *
 * ⚠ THESE CHECKS ARE CONVENIENCE, NOT AUTHORITY. The browser can only read a
 * file's NAME; the server reads its first bytes and decides the format from
 * those. A ZIP renamed to `.pdf` passes here and is refused there — correctly.
 *
 * The instinct on seeing that is to tighten this file. It cannot be tightened: a
 * file name carries no evidence about its contents. The server's answer is the
 * real one, and the same asymmetry is why the STORED `contentType` is
 * trustworthy enough to pick an icon from — it describes what the file is, not
 * what the upload claimed.
 */

/** Extensions the server's sniffer can match to an accepted format. */
export const ACCEPTED_EXTENSIONS = ['.pdf', '.png', '.jpg', '.jpeg', '.docx', '.xlsx', '.csv'] as const

/** For the file input's `accept`, which takes a comma-separated list. */
export const ACCEPT_ATTRIBUTE = ACCEPTED_EXTENSIONS.join(',')

/** Human list for helper text and error messages. */
export const ACCEPTED_LABEL = 'PDF, PNG, JPG, DOCX, XLSX or CSV'

/** The gateway's ceiling, applied to the WHOLE request body. */
const GATEWAY_LIMIT = 10 * 1024 * 1024

/**
 * Room left for the multipart envelope — the boundary lines and a
 * `Content-Disposition` header for each of the six fields.
 *
 * THIS IS THE POINT OF THE CONSTANT. The ceiling covers the entire body, not the
 * file, so a file of EXACTLY ten megabytes is already over it once the envelope
 * is added. The reference implementation checks `size > 10 * 1024 * 1024` and so
 * accepts a file certain to be rejected — after the caller has waited for the
 * whole upload, which is the exact wait the check exists to prevent.
 *
 * 64 KB is generous against an envelope measured in hundreds of bytes. Nobody
 * uploading a real document notices, and a whole class of late failure goes
 * away.
 */
const ENVELOPE_HEADROOM = 64 * 1024

/** The largest file this client will send. */
export const MAX_FILE_BYTES = GATEWAY_LIMIT - ENVELOPE_HEADROOM

/** The limit as callers should describe it. Not `9.94 MB` — nobody means that. */
export const MAX_FILE_LABEL = '10 MB'

function extensionOf(fileName: string): string {
  const dot = fileName.lastIndexOf('.')
  // No dot, or a leading dot with nothing before it: no usable extension.
  return dot > 0 ? fileName.slice(dot).toLowerCase() : ''
}

/**
 * Why this file cannot be uploaded, or `null` when it can.
 *
 * Returns a message rather than a boolean so the caller shows the reason instead
 * of a bare refusal — "too big" and "wrong format" need different fixes.
 */
export function validateFile(file: File): string | null {
  const ext = extensionOf(file.name)
  if (!ext) return `This file has no extension. Accepted formats: ${ACCEPTED_LABEL}.`
  if (!(ACCEPTED_EXTENSIONS as readonly string[]).includes(ext)) {
    return `${ext} files are not accepted. Accepted formats: ${ACCEPTED_LABEL}.`
  }
  if (file.size === 0) return 'This file is empty.'
  if (file.size > MAX_FILE_BYTES) return `This file is larger than ${MAX_FILE_LABEL}.`
  return null
}

/** The most documents one note carries — `Note.MaxDocuments` on the backend. Also the size of one upload batch. */
export const MAX_FILES = 10

/**
 * A title seeded from a picked file's name: the LAST extension dropped (so `Report.final.pdf` keeps
 * `Report.final`), a dot-file kept whole, and the result cut to the API's title limit.
 */
export function titleFromFileName(fileName: string): string {
  const dot = fileName.lastIndexOf('.')
  const stem = dot > 0 ? fileName.slice(0, dot) : fileName
  return stem.slice(0, DOCUMENT_TITLE_MAX)
}
