import type { Ref } from 'vue'
import { DOCUMENT_ROUTES } from './document-routes'
import type { Document } from '../types/document'

/**
 * Uploading several documents at once — what the note composer does before it writes the note.
 *
 * ONE REQUEST PER FILE, never one multipart body holding them all. The gateway caps a whole request at 10 MB, so
 * a batch in one body would turn a per-file limit into a per-batch one. One request each also keeps every
 * guarantee the single upload already had: its own transaction, its own blob clean-up, its own sniffed content
 * type.
 *
 * SEQUENTIAL, not parallel. A batch is at most ten files (`MAX_FILES`), and one at a time is what lets the field
 * say which file is going up truthfully.
 *
 * SOFT ON 403: a grant revoked mid-compose toasts and leaves the composer open instead of navigating away from
 * the reader's draft.
 */

export type DocumentUploadState = 'waiting' | 'uploading' | 'done' | 'failed'

/** Where one file of the running batch stands — read by position. */
export interface DocumentUploadStatus {
  state: DocumentUploadState
  /** The server's reason, on `failed` only. */
  error?: string
}

/** Per-file titles, the rest shared by every file. */
export interface DocumentUploadBatch {
  files: { file: File, title: string }[]
  documentTypeId: string
  description: string | null
}

export interface DocumentUploadOutcome {
  uploaded: Document[]
  /** By position in `files`, so the caller can keep exactly the refused ones. */
  failed: { index: number, error: string }[]
}

interface ProblemLike {
  title?: string
  detail?: string
  errors?: Record<string, string[]>
}

/**
 * The server's reason for refusing one file. A field error first — the problem's `detail` on a 400 is framework
 * boilerplate ("One or more validation errors occurred.") — then the problem's own sentence.
 */
export function uploadFailureReason(e: unknown): string {
  const problem = (e as { data?: ProblemLike } | undefined)?.data
  const firstFieldError = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined
  return firstFieldError
    ?? problem?.detail
    ?? problem?.title
    ?? (e instanceof Error ? e.message : 'Failed to upload the document')
}

/**
 * Posts each file of `batch` against one owner, in order, keeping `statuses` current as it goes. Never throws:
 * a refused file is recorded and the next one still goes up.
 *
 * EXACTLY ONE owner field, named for the kind (singular — the query filter uses plurals). The uploader is never
 * sent; the backend reads it from the token.
 */
export async function uploadEach(
  batch: DocumentUploadBatch,
  owner: { field: string, id: string },
  statuses: Ref<DocumentUploadStatus[]>,
): Promise<DocumentUploadOutcome> {
  const api = useApi()
  const outcome: DocumentUploadOutcome = { uploaded: [], failed: [] }
  statuses.value = batch.files.map(() => ({ state: 'waiting' }))

  for (const [index, item] of batch.files.entries()) {
    statuses.value[index] = { state: 'uploading' }
    const body = new FormData()
    body.append('file', item.file, item.file.name)
    body.append('title', item.title.trim())
    body.append('documentTypeId', batch.documentTypeId)
    // Omitted rather than sent empty: the API models absence as null, and an empty string would store one.
    if (batch.description) body.append('description', batch.description.trim())
    body.append(owner.field, owner.id)

    try {
      outcome.uploaded.push(await api.post<Document>(DOCUMENT_ROUTES.list, body, { forbidden: 'soft' }))
      statuses.value[index] = { state: 'done' }
    }
    catch (e) {
      const error = uploadFailureReason(e)
      outcome.failed.push({ index, error })
      statuses.value[index] = { state: 'failed', error }
    }
  }
  return outcome
}

/** The one summary a finished batch earns — per-file reasons sit against each file. */
export function uploadSummary(outcome: DocumentUploadOutcome): {
  severity: 'success' | 'warn' | 'error'
  summary: string
  detail?: string
  closes: boolean
} {
  const done = outcome.uploaded.length
  const failed = outcome.failed.length
  const documents = (n: number) => `${n} ${n === 1 ? 'document' : 'documents'}`
  if (!failed) return { severity: 'success', summary: done === 1 ? 'Document uploaded' : `${documents(done)} uploaded`, closes: true }
  if (!done) {
    return {
      severity: 'error',
      summary: 'No documents uploaded',
      detail: failed === 1 ? outcome.failed[0]!.error : `${failed} files were refused. Each one shows why against its file.`,
      closes: false,
    }
  }
  return {
    severity: 'warn',
    summary: `${done} of ${done + failed} documents uploaded`,
    detail: `${failed} failed. ${failed === 1 ? 'It is' : 'They are'} still listed with the reason.`,
    closes: false,
  }
}
