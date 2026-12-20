import { NOTE_ROUTES } from '../constants/note-routes'
import { NOTE_OWNER_FILTER } from '../types/note'
import type { CreateNotePayload, Note, NoteOwnerKind, NotePage, NotesListParams, NoteStatistics, NoteWriteOptions } from '../types/note'
import { noteOwnerIds } from '../constants/note-owner'
import { ok, fail, type StoreResult } from '~~/layers/shared/types/store-result'

/**
 * Owns the global notes list at `/notes` — filters, paging, and the two writes
 * this surface offers: a note against a picked record, and a retraction.
 *
 * Mirrors `useTasksListStore` / `useProjectsListStore`: filter refs a component
 * `v-model`s, and a store that never fetches on mutation by itself. A component
 * changes a ref, then calls `applyFilters()`. One user action → one request.
 *
 * THE OWNER IS ONE KIND AND ONE ID, not five arrays of state.
 *
 * The endpoint takes five identifier arrays and ORs them — including ACROSS
 * parameters, so `partnerIds=[a]&campaignIds=[b]` returns notes on a OR notes on
 * b. That has already produced a real bug report ("too many notes") from a filter
 * that widened where the reader expected narrowing. Five independent filter refs
 * would reproduce it by construction.
 *
 * So the state holds ONE owner and `buildParams` turns it into whichever array
 * the kind names. Exactly one owner array can ever be sent, and the
 * cross-parameter OR is unreachable rather than explained in a caption.
 *
 * SINGLE VALUES, sent as arrays of one. Every picker in the app holds
 * `string | undefined`, and the wire format is an array — the conversion lives
 * here rather than leaking a fake array into the controls.
 *
 * CARRIES A MUTATION, and it is the FIRST list store in this app that does — the
 * other three are read-only, with writes living in an entity store or a panel
 * store. Notes have no entity store, because notes have no detail page, so every
 * note write already sits beside a note read. `useNotesPanelStore` carries
 * `create` and `retract` for the same reason. Delegating to that store instead
 * would reload ITS owner-scoped query and leave this page's filtered feed
 * untouched. The rule that actually holds across the app is "writes live with the
 * reads they invalidate", and the read these writes invalidate is here.
 */

/** What the caller is filtering the feed down to, or nothing. */
export interface NoteOwnerFilter {
  kind: NoteOwnerKind
  id: string
}

export const useNotesListStore = defineStore('notesList', () => {
  const items = ref<Note[]>([])
  const loading = ref(false)
  const error = ref<string | null>(null)
  const saving = ref(false)
  const pageNumber = ref(1)
  /**
   * FIVE, where the other list stores open at twenty. Notes are prose, not rows:
   * five entries already fill the viewport, and twenty would be a wall of text
   * to scroll before reaching the paginator. It also has to match the page's
   * paginator threshold — the control appears above five records, so a larger
   * default would render a paginator with only one page in it.
   */
  const pageSize = ref(5)
  const totalCount = ref(0)
  const totalPages = ref(0)

  // ── Statistics state ──────────────────────────────────────────────────────
  // The strip's counts. They share this store's lifecycle and NOTHING ELSE: the
  // endpoint takes no parameters, so none of the filters below can move them.
  //
  // `null` until the first successful load, never after — a failure keeps the
  // last known figures, because a fabricated 0 is indistinguishable from a real
  // one on the very tile a reader checks to ask whether anything is recorded.
  const statistics = ref<NoteStatistics | null>(null)
  const statisticsLoading = ref(false)
  const statisticsError = ref<string | null>(null)

  // ── Filter state ────────────────────────────────────────────────────────────
  const search = ref('')
  /** Single, sent as an array of one — `UserPicker` holds one id. */
  const authorUserId = ref<string | null>(null)
  /** The two-step owner control's value. See the note above on why it is one. */
  const owner = ref<NoteOwnerFilter | null>(null)
  const createdFrom = ref<string | null>(null)
  const createdTo = ref<string | null>(null)
  /** AND: a note must carry every chosen tag. The server caps the list at 50. */
  const tagIds = ref<string[]>([])

  const hasActiveFilters = computed(() =>
    search.value.trim() !== ''
    || authorUserId.value != null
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
    if (authorUserId.value) params.authorUserIds = [authorUserId.value]

    // THE guard this store exists for: one owner in, one array out. There is no
    // path here that sets two.
    if (owner.value) {
      params[NOTE_OWNER_FILTER[owner.value.kind]] = [owner.value.id]
    }

    // Dates, NOT timestamps — the endpoint binds `DateOnly` and 400s on a time
    // component. The filter component builds these with `toIsoDate`; the store
    // only forwards what it is handed.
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
      const page = await api.get<NotePage>(NOTE_ROUTES.list, buildParams())
      items.value = page.items
      pageNumber.value = page.page
      pageSize.value = page.pageSize
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch (e) {
      // useApi already surfaces a toast; keep whatever we hold so a failed page
      // change doesn't wipe the feed the caller is reading.
      error.value = e instanceof Error ? e.message : 'Failed to load notes'
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Load the strip's counts. Called on page mount and NOWHERE ELSE — not from
   * `fetch`, `applyFilters`, `setPage`, `resetFilters`, `create` or `retract`.
   *
   * NO PARAMS ARGUMENT: the endpoint reads none, and it IGNORES unknown keys
   * rather than rejecting them, so a client that forwarded this store's filters
   * would keep getting 200s with unchanged figures — silently wrong.
   *
   * NO CACHE AND NO DEDUPE: with no parameters an identity guard has a constant
   * key, so every call after the first would be skipped and the figures would
   * freeze for the life of the store. Re-mount is the freshness mechanism.
   *
   * Note `retract()` moves a note OUT of the population these figures count —
   * `total` drops by one and `retracted` rises by one — but the strip is not
   * refreshed here either: one retraction does not justify a second request, and
   * the next mount corrects it.
   */
  async function fetchStatistics() {
    statisticsLoading.value = true
    statisticsError.value = null
    try {
      const api = useApi()
      statistics.value = await api.get<NoteStatistics>(NOTE_ROUTES.statistics)
    }
    catch (e) {
      // useApi already toasted; hold the message and keep what is on screen.
      statisticsError.value = e instanceof Error ? e.message : 'Failed to load note statistics'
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
   * The phone feed's Load more: the next page APPENDED under the notes already
   * read, filters intact. Its own `loadingMore`, not `loading`: the feed's
   * loading state blanks the entries, which appending must not do. A failure
   * keeps the notes and the page number (useApi has toasted), so the button can
   * try again.
   */
  const loadingMore = ref(false)
  const hasMore = computed(() => pageNumber.value < totalPages.value)

  async function loadMore() {
    if (!hasMore.value || loadingMore.value) return
    loadingMore.value = true
    try {
      const api = useApi()
      const page = await api.get<NotePage>(NOTE_ROUTES.list, {
        ...buildParams(),
        pageNumber: pageNumber.value + 1,
      })
      items.value = [...items.value, ...page.items]
      pageNumber.value = page.page
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch {
      // useApi already toasted; the notes on screen stay.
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
    authorUserId.value = null
    owner.value = null
    createdFrom.value = null
    createdTo.value = null
    tagIds.value = []
    return applyFilters()
  }

  /**
   * Writes a note against a record the CALLER PICKED, then reloads the current
   * page with the filters INTACT.
   *
   * Filters intact, deliberately: the new note can fall outside them — a
   * different owner than the one being filtered on, say — and then will not
   * appear. Silently widening someone's filters to reveal a row would be the
   * larger surprise, and the toast is what confirms the write. The same choice
   * `/tasks` makes after a create.
   *
   * NOT `applyFilters()` either: that resets to page one. Someone writing a note
   * from page three should stay on page three.
   *
   * The panel store has its own `create` for the LOCKED case, where the owner is
   * the record the feed is showing rather than one chosen from a picker. Both
   * build the payload through `noteOwnerIds`, so the five owner fields have one
   * implementation.
   */
  async function create(
    body: string,
    // `target` is what the note is ABOUT, not the `owner` ref above, which is
    // what the feed is FILTERED to. The two are separate on purpose: writing a
    // note against one record while reading another's is ordinary.
    //
    // No author parameter: the server takes it from the token.
    target: NoteOwnerFilter,
    // The incident flag and the optional follow-up. Identical to the panel
    // store's third argument, and the payload lines below match it line for
    // line — which is what keeps two `create` methods safe to have.
    options?: NoteWriteOptions,
  ): Promise<StoreResult<Note>> {
    saving.value = true
    try {
      const api = useApi()
      const payload: CreateNotePayload = {
        body: body.trim(),
        ...noteOwnerIds(target.kind, target.id),
        isIncident: options?.isIncident ?? false,
        // Spread, so an absent follow-up contributes NO KEY — see the panel
        // store, where the same line carries the reason.
        ...(options?.followUp ? { followUp: options.followUp } : {}),
        // Same rule for tags: an untagged note sends no key. Copied, so the caller's array is not the payload's.
        ...(options?.tagIds?.length ? { tagIds: [...options.tagIds] } : {}),
        // And for documents: none attached, no key.
        ...(options?.documentIds?.length ? { documentIds: [...options.documentIds] } : {}),
      }
      const created = await api.post<Note>(
        NOTE_ROUTES.create,
        payload as unknown as Record<string, unknown>,
      )
      await fetch()
      return ok(created)
    }
    catch (e) {
      // useApi already surfaced the reason; the composer keeps its draft.
      return fail(e instanceof Error ? e.message : 'Failed to write the note')
    }
    finally {
      saving.value = false
    }
  }

  /**
   * Retracts a note and reloads the CURRENT page with the filters INTACT.
   *
   * Not `applyFilters()`: that would drag the caller back to page one. A
   * retraction from page three should leave them on page three, one note lighter.
   *
   * Author-only server-side; the control that calls this is only offered on the
   * caller's own notes, so the 403 path should not be reachable from the UI.
   */
  async function retract(id: string): Promise<StoreResult<true>> {
    saving.value = true
    try {
      const api = useApi()
      await api.del(NOTE_ROUTES.retract(id))
      await fetch()
      return ok(true)
    }
    catch (e) {
      return fail(e instanceof Error ? e.message : 'Failed to retract the note')
    }
    finally {
      saving.value = false
    }
  }

  return {
    items, loading, error, saving, pageNumber, pageSize, totalCount, totalPages,
    statistics, statisticsLoading, statisticsError,
    loadingMore, hasMore,
    search, authorUserId, owner, createdFrom, createdTo, tagIds,
    hasActiveFilters,
    fetch, fetchStatistics, setPage, loadMore, applyFilters, resetFilters, create, retract,
  }
})

/** Re-exported so a component can type its owner state without the store. */
export type { NotesListParams }
