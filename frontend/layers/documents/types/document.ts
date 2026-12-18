import type { CatalogueItem } from '~~/layers/shared/types/catalogue'
import type { ModuleStatistics, StatusBucket } from '~~/layers/shared/types/statistics'

/**
 * An embedded reference on a document: id + display name.
 *
 * Declared locally rather than shared with `NoteRef` / `TaskRef` / `UserRef`,
 * following the duplication the app chose deliberately — `access.ts` states the
 * rule: each layer owns the shape of the references it reads.
 */
export interface DocumentRef {
  id: string
  name: string
}

/** A note as a document lists it: who wrote it, when, what it says and what it was filed under. */
export interface DocumentNote {
  id: string
  body: string
  author: DocumentRef
  createdOnUtc: string
  tags: CatalogueItem[]
}

/** The kinds of record a document can hang off. */
export type DocumentOwnerKind = 'partner' | 'campaign' | 'project' | 'contact' | 'task'

/**
 * The two owner mappings, side by side ON PURPOSE.
 *
 * The QUERY takes arrays and so its parameters are PLURAL; the multipart WRITE
 * takes one id and so its fields are SINGULAR. `partnerIds` versus `partnerId`
 * is one character, and using the wrong one produces a request the server
 * ignores rather than rejects — a filter that quietly matches everything, or an
 * upload that fails the "exactly one owner" rule while looking correct.
 *
 * Neither is derived from the other. Both are read by two stores each.
 */

/** Query parameter per owner kind — PLURAL, because the filter takes arrays. */
export const DOCUMENT_OWNER_FILTER: Record<DocumentOwnerKind, keyof DocumentsListParams> = {
  partner: 'partnerIds',
  campaign: 'campaignIds',
  project: 'projectIds',
  contact: 'contactIds',
  task: 'taskIds',
}

/** Multipart field per owner kind — SINGULAR, because a write names exactly one. */
export const DOCUMENT_OWNER_FIELD: Record<DocumentOwnerKind, string> = {
  partner: 'partnerId',
  campaign: 'campaignId',
  project: 'projectId',
  contact: 'contactId',
  task: 'taskId',
}

/**
 * A document, from `GET /api/documents` — and from `POST` and `PUT`, which
 * return the same shape. There is only ONE document DTO: a list row is the whole
 * record, nothing deferred.
 *
 * That is why no detail route exists and none is needed. `GET /api/documents/{id}`
 * is not in the contract, and a detail page would re-render what the caller is
 * already looking at.
 */
export interface Document {
  id: string
  title: string
  description: string | null
  /**
   * `{ id, name }` only. It carried a `code` for a while, which the endpoint
   * never returns: every reference in this contract comes back as id and name,
   * and `code` exists only on the directory rows for currency, country and
   * campaign type. Nothing read it, so it was a claim in the type rather than a
   * crash.
   */
  documentType: DocumentRef
  /** `name` falls back to the id when the user mirror has no row for them. */
  uploadedBy: DocumentRef

  /**
   * EXACTLY ONE of the five is non-null — stricter than a note, where none is
   * legal. The API refuses a document with zero owners and refuses one with two.
   *
   * Typed nullable because four of them always are; a row with none is a
   * contract violation rather than a state to render. See `documentOwner`.
   */
  partner: DocumentRef | null
  campaign: DocumentRef | null
  /** `name` is the project's TITLE. */
  project: DocumentRef | null
  contact: DocumentRef | null
  /** `name` is the task's TITLE, as with `project`. */
  task: DocumentRef | null

  originalFileName: string
  /**
   * ⚠ SNIFFED FROM THE BYTES, never the type the browser declared. A PDF
   * uploaded as `image/png` is stored and reported as `application/pdf`.
   *
   * So this is trustworthy for choosing an icon or deciding what can be
   * previewed — it describes the file, not the upload.
   */
  contentType: string
  sizeBytes: number

  /**
   * The document's tags, by name. Chosen at upload, replaced in full by the metadata edit. A tag retired since it
   * was attached still appears, and stays on the document until an edit drops it.
   */
  tags: CatalogueItem[]
  /**
   * The notes this document is attached to, newest first. A retracted note drops out.
   *
   * ALWAYS AN ARRAY, and empty both when no note carries it and when the caller lacks `notes.read` — the list
   * is only resolved for a reader of notes. An upload response always carries none.
   */
  notes: DocumentNote[]

  createdOnUtc: string
  createdBy: string | null
  lastModifiedOnUtc: string | null
  lastModifiedBy: string | null
}

/**
 * The paged envelope. The request takes `pageNumber` while the response names it
 * `page` — the same asymmetry every other list in this app carries.
 *
 * `totalCount` reflects the FILTER, not the table. Deleted documents never
 * appear in either.
 */
/**
 * `GET /api/documents/statistics` — the counts behind the stats strip. No
 * parameters; see `ModuleStatistics` for the shared rules.
 *
 * `total` is the READ-VISIBLE library: every document any read can reach.
 *
 * `deleted` counts documents OUTSIDE `total`, and contributes NO BYTES to
 * `totalSizeBytes` either. It is bounded by nothing in this response and is a
 * subset of nothing — `total + deleted` is not a quantity anyone asked for.
 *
 * THE VERB IS THIS MODULE'S. Notes publish `retracted` for the same shape of
 * figure; a note is append-only and is retracted, a document has an honest
 * delete. Do not normalise the two into one word — the difference records what
 * each module actually does.
 *
 * `totalSizeBytes` is a SUM IN BYTES, `int64` on the wire, and it counts the
 * VISIBLE library only. Deleted documents still occupy the underlying storage
 * and are absent from this figure, so it is NOT storage used, consumed, or
 * billed — labelling it that way would be wrong by exactly the deleted rows.
 * Render it SCALED with its unit (`8.4 GB`) rather than as grouped digits:
 * `8,419,234,567` is legible and still means nothing to a reader.
 *
 * `byType` is an OPEN catalogue axis — GUID ids, only types in use.
 *
 * `byContentType` is OPEN TOO, and for a reason worth keeping: the upload
 * sniffer accepts exactly six media types and refuses the rest, so the domain IS
 * bounded — but nobody CURATES that set the way a catalogue is curated, and
 * completeness is a promise that needs a party to hold to it. So: only values in
 * use, no seeded zeros, and the media type as both `id` and `name`. That raw
 * string is the label; `document-format.ts` maps the known ones to "PDF",
 * "Spreadsheet" and so on, and that map is INCOMPLETE by construction — a media
 * type it does not know renders as sent rather than disappearing.
 *
 * `byOwnerKind` is a CLOSED axis with no backing column — a `CASE` over the five
 * owner foreign keys. Its members match `NoteOwnerKind`'s exactly TODAY, and the
 * two sets are still declared separately: equal sets are a coincidence of the
 * current model, and the first aggregate that accepts a note but not an upload
 * would leave a shared set forcing a permanently-zero bucket on one module.
 *
 * No `byUploader` axis and no `uploaded` counter: a user is an aggregate
 * instance (no bucket ceiling) and the uploader reference is mandatory (the
 * count would always equal `total`). No tally — a document has no multi-valued
 * reference.
 */
export interface DocumentStatistics extends ModuleStatistics {
  /** Documents hidden from every read. OUTSIDE `total` and outside the bytes. */
  deleted: number
  /** SUM of the VISIBLE documents' bytes. Not a storage figure — see above. */
  totalSizeBytes: number
  /** OPEN — document type catalogue: GUID ids, count-desc, unused types omitted. */
  byType: StatusBucket[]
  /** OPEN — media type as both `id` and `name`. Bounded in code, curated by nobody. */
  byContentType: StatusBucket[]
  /** CLOSED and DERIVED — Partner, Campaign, Project, Contact, Task. */
  byOwnerKind: StatusBucket[]
}

export interface DocumentPage {
  items: Document[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/**
 * The documents query.
 *
 * EVERY array is OR — including ACROSS parameters, so `partnerIds` and
 * `campaignIds` together WIDEN rather than narrow. The store sends one owner
 * array at a time so that outcome is unreachable; see `useDocumentsListStore`.
 *
 * `pageSize` is capped at 100 server-side; above it the endpoint 400s rather
 * than clamping.
 */
export interface DocumentsListParams {
  /** Substring over title AND description, case-insensitive. */
  search?: string
  documentTypeIds?: string[]
  uploadedByUserIds?: string[]
  partnerIds?: string[]
  campaignIds?: string[]
  projectIds?: string[]
  contactIds?: string[]
  taskIds?: string[]
  /**
   * A DATE, `YYYY-MM-DD` — not a timestamp. Built with
   * `useAppFormatters().toIsoDate()`, which reports the caller's LOCAL calendar
   * date.
   *
   * ⚠ The endpoint reads it as a whole UTC day, inclusive at both ends. For a
   * caller east of UTC the matched window is offset by their zone at both ends —
   * at UTC+3, three hours of their local day are excluded at the start and three
   * unexpected hours included at the end. Not expressible away: the parameter is
   * a date, not an instant.
   */
  createdFrom?: string
  /** A DATE, `YYYY-MM-DD`, inclusive. See `createdFrom`. */
  createdTo?: string
  /** AND: a document must carry every listed tag, unlike the other arrays, which OR. Max 50. */
  tagIds?: string[]
  pageNumber: number
  pageSize: number
}

/**
 * The `PUT /api/documents/{id}` body.
 *
 * EVERY FIELD REQUIRED, and that is the type doing real work: the endpoint
 * REPLACES them all, so omitting `description` CLEARS it, and omitting `tagIds`
 * clears the tags. A partial-update
 * shape would let a caller correct a title and silently erase the description.
 *
 * `description` is `string | null` rather than optional for the same reason —
 * clearing it is an explicit `null`, never an omission.
 *
 * The FILE and the OWNER are absent because they are not editable. Replacing a
 * file means uploading a new document; there is no endpoint for swapping one.
 */
export interface UpdateDocumentPayload {
  /** Required, trimmed, at most 200 characters. */
  title: string
  documentTypeId: string
  /** At most 2000 characters. `null` clears it. */
  description: string | null
  /**
   * REQUIRED like the rest, and for the same reason: the endpoint replaces the tags too, so an omitted `tagIds`
   * CLEARS every tag. A retired tag the document already holds may be kept; a newly added one must be active.
   * Max 50.
   */
  tagIds: string[]
}

/** The API's own limits. */
export const DOCUMENT_TITLE_MAX = 200
export const DOCUMENT_DESCRIPTION_MAX = 2000
