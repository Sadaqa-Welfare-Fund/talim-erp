import { DOCUMENT_ROUTES } from '../constants/document-routes'
import { DOCUMENT_OWNER_FILTER, DOCUMENT_OWNER_FIELD } from '../types/document'
import type {
  Document,
  DocumentOwnerKind,
  DocumentPage,
  DocumentsListParams,
  UpdateDocumentPayload,
} from '../types/document'
import { ok, fail, type StoreResult } from '~~/layers/shared/types/store-result'

/**
 * Fixed, not a default — there is no control to change it. Every embedded panel
 * in the app shows five at a time via `AppPaginator`.
 */
const PAGE_SIZE = 5

/**
 * Owns the documents embedded in a record's detail page, and the whole query
 * behind them.
 *
 * SEPARATE FROM `useDocumentsListStore`, and that separation is the reason this
 * file exists. The list store holds `/documents`'s filters — a search term, a
 * type, a date window someone set and walked away from. A panel loading into it
 * would clobber all of that, and reloading the page would clobber the panel.
 * Two surfaces, two queries, two stores. `useNotesPanelStore` sits beside
 * `useNotesListStore` for the same reason.
 *
 * ONE PARAMETERISED LOADER. `loadForOwner(kind, id)` serves all five owner
 * kinds, because one `DocumentsPanel` serves all five detail pages — they differ
 * in a single argument.
 *
 * Writes reload THIS record's documents, never the page's. That is the rule the
 * app actually follows: writes live with the reads they invalidate.
 */
export const useDocumentsPanelStore = defineStore('documentsPanel', () => {
  const items = ref<Document[]>([])
  const loading = ref(false)
  const saving = ref(false)
  const totalCount = ref(0)
  const totalPages = ref(0)

  function emptyQuery(): DocumentsListParams {
    return { pageNumber: 1, pageSize: PAGE_SIZE }
  }

  const query = ref<DocumentsListParams>(emptyQuery())
  /** Which record the panel is showing — kept so a write can address the same owner. */
  const owner = ref<{ kind: DocumentOwnerKind, id: string } | null>(null)

  /**
   * Guards against out-of-order responses. Only the newest request may write —
   * and that matters more than stale rows: the response also carries the page
   * number, so a late reply would drag the paginator back to a page the caller
   * has already left.
   */
  let requestToken = 0

  async function load() {
    const token = ++requestToken
    loading.value = true
    try {
      const api = useApi()
      const q = query.value
      const page = await api.get<DocumentPage>(DOCUMENT_ROUTES.list, {
        // Only the owner filter this panel drives is ever set. The rest of
        // `DocumentsListParams` is modelled but unexposed here, so nothing else
        // can leak into the query string.
        ...(q.partnerIds?.length ? { partnerIds: q.partnerIds } : {}),
        ...(q.campaignIds?.length ? { campaignIds: q.campaignIds } : {}),
        ...(q.projectIds?.length ? { projectIds: q.projectIds } : {}),
        ...(q.contactIds?.length ? { contactIds: q.contactIds } : {}),
        ...(q.taskIds?.length ? { taskIds: q.taskIds } : {}),
        pageNumber: q.pageNumber,
        pageSize: q.pageSize,
      })
      if (token !== requestToken) return
      items.value = page.items
      query.value.pageNumber = page.page
      query.value.pageSize = page.pageSize
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch {
      // useApi already surfaced the error; keep whatever we hold so a failed
      // page change doesn't wipe the list the caller is reading.
    }
    finally {
      // A superseded request must not clear the flag the newest one still owns.
      if (token === requestToken) loading.value = false
    }
  }

  /**
   * Loads one record's documents from a CLEAN query. Rebuilt from `emptyQuery()`
   * rather than mutated, which is what stops a previous owner's filter surviving
   * a switch between records — or between owner KINDS, since one store serves
   * all five.
   */
  function loadForOwner(kind: DocumentOwnerKind, id: string) {
    owner.value = { kind, id }
    query.value = { ...emptyQuery(), [DOCUMENT_OWNER_FILTER[kind]]: [id] }
    items.value = []
    return load()
  }

  /** Moves within the current result set. */
  function setPage({ page }: { page: number }) {
    // The paginator is zero-based; the API is one-based. Page size is fixed, so
    // the event's `rows` is NOT read — that omission is what makes an arbitrary
    // page size unreachable from the UI.
    query.value.pageNumber = page + 1
    return load()
  }

  /**
   * Uploads against the record the panel is showing, then reloads it.
   *
   * The owner is FORCED from `owner`, never taken from the caller: the panel's
   * upload modal runs in its locked mode precisely so this cannot disagree with
   * the banner the caller just read.
   */
  async function create(input: {
    file: File
    title: string
    documentTypeId: string
    description: string | null
    /** Absent or empty means untagged. Each must exist and be active. */
    tagIds?: string[]
  }): Promise<StoreResult<Document>> {
    const current = owner.value
    if (!current) return fail('No record is selected')

    saving.value = true
    try {
      const body = new FormData()
      body.append('file', input.file, input.file.name)
      body.append('title', input.title.trim())
      body.append('documentTypeId', input.documentTypeId)
      if (input.description) body.append('description', input.description.trim())
      body.append(DOCUMENT_OWNER_FIELD[current.kind], current.id)
      // One repeated field per tag — how a multipart form carries a list. None at all for an untagged upload.
      for (const tagId of input.tagIds ?? []) body.append('tagIds', tagId)

      const api = useApi()
      const created = await api.post<Document>(DOCUMENT_ROUTES.list, body)
      await loadForOwner(current.kind, current.id)
      return ok(created)
    }
    catch (e) {
      // useApi already surfaced the reason; the dialog keeps every field.
      return fail(e instanceof Error ? e.message : 'Failed to upload the document')
    }
    finally {
      saving.value = false
    }
  }

  /** Replaces a document's metadata, then reloads this record's documents. */
  async function update(id: string, payload: UpdateDocumentPayload): Promise<StoreResult<Document>> {
    const current = owner.value
    saving.value = true
    try {
      const api = useApi()
      const updated = await api.put<Document>(
        DOCUMENT_ROUTES.update(id),
        payload as unknown as Record<string, unknown>,
      )
      if (current) await loadForOwner(current.kind, current.id)
      return ok(updated)
    }
    catch (e) {
      return fail(e instanceof Error ? e.message : 'Failed to save the document')
    }
    finally {
      saving.value = false
    }
  }

  /**
   * Deletes a document and reloads. Gated on `srm:documents.manage` server-side
   * with NO author rule — unlike a note's retract, anyone with manage may delete
   * anyone's document, and the UI does not invent a restriction the API lacks.
   */
  async function remove(id: string): Promise<StoreResult<true>> {
    const current = owner.value
    saving.value = true
    try {
      const api = useApi()
      await api.del(DOCUMENT_ROUTES.remove(id))
      if (current) await loadForOwner(current.kind, current.id)
      return ok(true)
    }
    catch (e) {
      return fail(e instanceof Error ? e.message : 'Failed to delete the document')
    }
    finally {
      saving.value = false
    }
  }

  return {
    items,
    loading,
    saving,
    totalCount,
    totalPages,
    query,
    owner,
    pageSize: PAGE_SIZE,
    loadForOwner,
    setPage,
    create,
    update,
    remove,
  }
})
