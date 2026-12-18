import { DOCUMENT_ROUTES } from '../constants/document-routes'
import { DOCUMENT_OWNER_FILTER, DOCUMENT_OWNER_FIELD } from '../types/document'
import type {
  Document,
  DocumentOwnerKind,
  DocumentPage,
  DocumentsListParams,
  DocumentStatistics,
  UpdateDocumentPayload,
} from '../types/document'
import { ok, fail, type StoreResult } from '~~/layers/shared/types/store-result'

/**
 * Owns the documents list at `/documents` — filters, paging, and the three
 * writes this surface offers: upload, metadata edit, and delete.
 *
 * Mirrors `useNotesListStore` closely, including the reason it exists in this
 * shape:
 *
 * THE OWNER IS ONE KIND AND ONE ID, not five arrays of state. The endpoint takes
 * five identifier arrays and ORs them ACROSS parameters, so
 * `partnerIds=[a]&campaignIds=[b]` returns documents on a OR on b — a second
 * choice WIDENS where every instinct says it narrows. Holding one owner and
 * letting `buildParams` pick the array makes that unreachable rather than
 * something a caption has to explain. The same confusion was reported on notes
 * before the guard existed.
 *
 * SINGLE VALUES SENT AS ARRAYS OF ONE. Every picker in the app holds
 * `string | undefined`; the wire format is an array. The conversion lives here
 * rather than leaking a fake array into the controls.
 *
 * CARRIES WRITES, like `useNotesListStore` and unlike the other three list
 * stores. Documents have no entity store because they have no detail page, so
 * every document write sits beside a document read. The rule that actually holds
 * across the app is "writes live with the reads they invalidate".
 */

/** What the caller is filtering down to, or nothing. */
export interface DocumentOwnerFilter {
  kind: DocumentOwnerKind
  id: string
}

export const useDocumentsListStore = defineStore('documentsList', () => {
  const items = ref<Document[]>([])
  const loading = ref(false)
  const error = ref<string | null>(null)
  const saving = ref(false)
  const pageNumber = ref(1)
  /** Twenty, the endpoint's own default. Rows of fields, unlike the notes feed. */
  const pageSize = ref(20)
  const totalCount = ref(0)
  const totalPages = ref(0)

  // ── Statistics state ──────────────────────────────────────────────────────
  // The strip's library figures. They share this store's lifecycle and NOTHING
  // ELSE: the endpoint takes no parameters, so none of the filters below can
  // move them.
  //
  // `null` until the first successful load, never after — a failure keeps the
  // last known figures, because a fabricated 0 is indistinguishable from a real
  // one on the very tile a reader checks to ask whether the library is empty.
  const statistics = ref<DocumentStatistics | null>(null)
  const statisticsLoading = ref(false)
  const statisticsError = ref<string | null>(null)

  // ── Filter state ────────────────────────────────────────────────────────────
  const search = ref('')
  const documentTypeIds = ref<string[]>([])
  /** Single, sent as an array of one — `UserPicker` holds one id. */
  const uploadedByUserId = ref<string | null>(null)
  /** The two-step owner control's value. See the note above on why it is one. */
  const owner = ref<DocumentOwnerFilter | null>(null)
  const createdFrom = ref<string | null>(null)
  const createdTo = ref<string | null>(null)
  /** AND: a document must carry every chosen tag. The server caps the list at 50. */
  const tagIds = ref<string[]>([])

  const hasActiveFilters = computed(() =>
    search.value.trim() !== ''
    || documentTypeIds.value.length > 0
    || uploadedByUserId.value != null
    || owner.value != null
    || createdFrom.value != null
    || createdTo.value != null
    || tagIds.value.length > 0,
  )

  function buildParams(): Record<string, unknown> {
    const params: Record<string, unknown> = {
      pageNumber: pageNumber.value,
      pageSize: pageSize.value,
    }

    const term = search.value.trim()
    if (term) params.search = term
    if (documentTypeIds.value.length) params.documentTypeIds = documentTypeIds.value
    if (uploadedByUserId.value) params.uploadedByUserIds = [uploadedByUserId.value]

    // THE guard this store exists for: one owner in, one array out. There is no
    // path here that sets two.
    if (owner.value) {
      params[DOCUMENT_OWNER_FILTER[owner.value.kind]] = [owner.value.id]
    }

    // Dates, NOT timestamps. Built by the filter component with `toIsoDate` (the
    // caller's LOCAL day); the endpoint reads each as a whole UTC day, so a
    // caller east of UTC gets a window offset at both ends. Not fixable here —
    // the parameter is a date, not an instant.
    if (createdFrom.value != null) params.createdFrom = createdFrom.value
    if (createdTo.value != null) params.createdTo = createdTo.value
    if (tagIds.value.length) params.tagIds = tagIds.value
    return params
  }

  async function fetch() {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const page = await api.get<DocumentPage>(DOCUMENT_ROUTES.list, buildParams())
      items.value = page.items
      pageNumber.value = page.page
      pageSize.value = page.pageSize
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch (e) {
      // useApi already surfaces a toast; keep whatever we hold so a failed page
      // change doesn't wipe the list the caller is reading.
      error.value = e instanceof Error ? e.message : 'Failed to load documents'
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Load the library figures. Called on page mount and NOWHERE ELSE — not from
   * `fetch`, `applyFilters`, `setPage`, `resetFilters`, `create`, `update` or
   * `remove`.
   *
   * NO PARAMS ARGUMENT: the endpoint reads none, and it IGNORES unknown keys
   * rather than rejecting them, so a client that forwarded this store's filters
   * would keep getting 200s with unchanged figures — silently wrong.
   *
   * NO CACHE AND NO DEDUPE: with no parameters an identity guard has a constant
   * key, so every call after the first would be skipped and the figures would
   * freeze for the life of the store. Re-mount is the freshness mechanism.
   *
   * `create()` and `remove()` do move these numbers — an upload adds bytes, a
   * delete moves a document out of `total` and into `deleted` — and neither
   * refreshes the strip: one write does not justify a second request, and the
   * next mount corrects it.
   */
  async function fetchStatistics() {
    statisticsLoading.value = true
    statisticsError.value = null
    try {
      const api = useApi()
      statistics.value = await api.get<DocumentStatistics>(DOCUMENT_ROUTES.statistics)
    }
    catch (e) {
      // useApi already toasted; hold the message and keep what is on screen.
      statisticsError.value = e instanceof Error ? e.message : 'Failed to load document statistics'
    }
    finally {
      statisticsLoading.value = false
    }
  }

  /** Move to a specific page/size (paginator) without touching filters. */
  function setPage(next: { pageNumber: number, pageSize: number }) {
    pageNumber.value = next.pageNumber
    pageSize.value = next.pageSize
    return fetch()
  }

  /**
   * The phone list's Load more: the next page APPENDED under the documents
   * already read, filters intact. Its own `loadingMore`, not `loading`: the
   * list's loading state blanks the rows, which appending must not do. A
   * failure keeps the rows and the page number (useApi has toasted), so the
   * button can try again.
   */
  const loadingMore = ref(false)
  const hasMore = computed(() => pageNumber.value < totalPages.value)

  async function loadMore() {
    if (!hasMore.value || loadingMore.value) return
    loadingMore.value = true
    try {
      const api = useApi()
      const page = await api.get<DocumentPage>(DOCUMENT_ROUTES.list, {
        ...buildParams(),
        pageNumber: pageNumber.value + 1,
      })
      items.value = [...items.value, ...page.items]
      pageNumber.value = page.page
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch {
      // useApi already toasted; the rows on screen stay.
    }
    finally {
      loadingMore.value = false
    }
  }

  /** Apply the current filter state, landing back on page 1. */
  function applyFilters() {
    pageNumber.value = 1
    return fetch()
  }

  /** Return every filter to its default, then reload. */
  function resetFilters() {
    search.value = ''
    documentTypeIds.value = []
    uploadedByUserId.value = null
    owner.value = null
    createdFrom.value = null
    createdTo.value = null
    tagIds.value = []
    return applyFilters()
  }

  /**
   * Uploads a document, then reloads the current page with the filters INTACT.
   *
   * BUILDS THE `FormData` HERE rather than taking one from the component, so the
   * multipart field names live beside the routes that consume them. A component
   * assembling its own would put the wire format in the template layer, where
   * the next caller would copy it approximately.
   *
   * `useApi` needs nothing for multipart: its request hook returns early on a
   * `FormData` body instead of forcing `Content-Type: application/json`, so the
   * browser sets the type with its own boundary and the proxy forwards it. Most
   * fetch wrappers set that header unconditionally and break multipart with a
   * 400 nobody can explain; this one was written for it.
   *
   * The UPLOADER IS NOT SENT. The backend takes it from the token — there is no
   * field for it, and inventing one would be ignored at best.
   *
   * Filters intact, deliberately: the new document may fall outside them and
   * then will not appear. The toast confirms the write; silently widening
   * someone's filters to reveal a row would be the larger surprise.
   */
  async function create(input: {
    file: File
    title: string
    documentTypeId: string
    description: string | null
    owner: DocumentOwnerFilter
    /** Absent or empty means untagged. Each must exist and be active. */
    tagIds?: string[]
  }): Promise<StoreResult<Document>> {
    saving.value = true
    try {
      const body = new FormData()
      body.append('file', input.file, input.file.name)
      body.append('title', input.title.trim())
      body.append('documentTypeId', input.documentTypeId)
      // Omitted rather than sent empty: the API models absence as null, and an
      // empty string would store one.
      if (input.description) body.append('description', input.description.trim())
      // EXACTLY ONE owner field, named for the chosen kind. Zero is a 400 and so
      // is two; taking a single `{ kind, id }` makes both unreachable.
      body.append(DOCUMENT_OWNER_FIELD[input.owner.kind], input.owner.id)
      // One repeated field per tag — how a multipart form carries a list. None at all for an untagged upload.
      for (const tagId of input.tagIds ?? []) body.append('tagIds', tagId)

      const api = useApi()
      const created = await api.post<Document>(DOCUMENT_ROUTES.list, body)
      await fetch()
      return ok(created)
    }
    catch (e) {
      // useApi already surfaced the reason — a 400 for a file whose bytes are
      // not the format its name claimed, or a 413 if the envelope pushed an
      // almost-limit file over. The dialog keeps every field, including the file.
      return fail(e instanceof Error ? e.message : 'Failed to upload the document')
    }
    finally {
      saving.value = false
    }
  }

  /**
   * Replaces a document's metadata, then reloads the CURRENT page with the
   * filters INTACT.
   *
   * The payload type requires all three fields, which is the point: the endpoint
   * REPLACES all three, so omitting `description` clears it. A partial-update
   * shape would let someone correct a title and silently erase the description.
   *
   * Not `applyFilters()`: editing from page three should leave the caller there.
   * The edited document can also fall outside the current filters — a changed
   * type, say — and then disappears from the page. The toast is what confirms
   * the save; widening someone's filters to keep a row visible would surprise
   * more than the row going away.
   */
  async function update(id: string, payload: UpdateDocumentPayload): Promise<StoreResult<Document>> {
    saving.value = true
    try {
      const api = useApi()
      const updated = await api.put<Document>(
        DOCUMENT_ROUTES.update(id),
        payload as unknown as Record<string, unknown>,
      )
      await fetch()
      return ok(updated)
    }
    catch (e) {
      // useApi already surfaced the reason. The form keeps its draft.
      //
      // No concurrency response is defined for this endpoint — an earlier note
      // here claimed a 409 on a simultaneous edit, which the contract does not
      // describe. Its only 409s are in Identity, and the catalogues go out of
      // their way to say a collision is a 400 "not a 409".
      return fail(e instanceof Error ? e.message : 'Failed to save the document')
    }
    finally {
      saving.value = false
    }
  }

  /**
   * Deletes a document and reloads the current page with the filters intact.
   *
   * NO AUTHOR RULE, unlike a note's retract. The endpoint gates on
   * `srm:documents.manage` alone, so anyone holding it may delete anyone's
   * document — and the UI must not invent a restriction the server does not
   * apply. Deleting twice answers 404 rather than erroring.
   */
  async function remove(id: string): Promise<StoreResult<true>> {
    saving.value = true
    try {
      const api = useApi()
      await api.del(DOCUMENT_ROUTES.remove(id))
      await fetch()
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
    items, loading, error, saving, pageNumber, pageSize, totalCount, totalPages,
    statistics, statisticsLoading, statisticsError,
    loadingMore, hasMore,
    search, documentTypeIds, uploadedByUserId, owner, createdFrom, createdTo, tagIds,
    hasActiveFilters,
    fetch, fetchStatistics, setPage, loadMore, applyFilters, resetFilters, create, update, remove,
  }
})

/** Re-exported so a component can type its filter state without the store. */
export type { DocumentsListParams }
