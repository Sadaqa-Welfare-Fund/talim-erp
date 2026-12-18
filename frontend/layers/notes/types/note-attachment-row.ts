import type { Document } from '~~/layers/documents/types/document'
import type { DocumentUploadStatus } from '~~/layers/documents/constants/document-upload'

/**
 * One line of the composer's attachments field.
 *
 * `new` is a file picked from the device, still to be uploaded; `existing` is a stored document — chosen from
 * the picker, or a `new` row whose upload already landed. That conversion is what makes a retry safe: after a
 * partial failure the uploaded rows are `existing`, so the next submit uploads only what is still `new`.
 *
 * `key` is stable across the conversion, so the row keeps its place and its DOM node.
 */
export type NoteAttachmentRow =
  | { kind: 'new', key: string, file: File, title: string, titleError?: string, status?: DocumentUploadStatus }
  | { kind: 'existing', key: string, document: Document }

let nextKey = 0

/** A key unique for the session — rows are never persisted, so a counter is enough. */
export function attachmentRowKey(): string {
  return `att-${nextKey++}`
}
