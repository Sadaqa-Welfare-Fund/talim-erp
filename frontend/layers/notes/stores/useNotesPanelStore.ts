import { NOTE_ROUTES } from '../constants/note-routes'
import { NOTE_OWNER_FILTER } from '../types/note'
import { noteOwnerIds } from '../constants/note-owner'
import type { CreateNotePayload, Note, NoteOwnerKind, NotePage, NotesListParams, NoteWriteOptions } from '../types/note'
import { ok, fail, type StoreResult } from '~~/layers/shared/types/store-result'

/**
 * Fixed, not a default — there is no control to change it. Every embedded panel
 * in the app shows five at a time via `AppPaginator`.
 */
const PAGE_SIZE = 5

/**
 * Owns the note feed embedded in a record's detail page, and the whole query
 * behind it. Keeps the embedded-panel discipline `useProjectsStore` set and
 * `useTasksPanelStore` copied: a fixed page size no control can change, the
 * filter and page number coupled in one query, and a request token so only the
 * newest response may write.
 *
 * ONE PARAMETERISED LOADER, where the tasks panel store has four named ones.
 * That difference tracks the components: tasks has four sibling panels, each
 * wording its own create-blocked reason, so four `loadForX` read well at four
 * call sites. Notes has ONE parameterised panel — no owner-specific rule exists
 * to give a second file a reason — so a single `loadForOwner(kind, id)` matches
 * the shape of its only caller.
 *
 * Writes reload rather than splicing. The feed is ordered `createdOnUtc` DESC,
 * so a new note belongs at the top of page one — which is exactly what a reload
 * produces, and it keeps `totalCount` and the paginator honest, which a local
 * insert would not.
 */
export const useNotesPanelStore = defineStore('notesPanel', () => {
  const items = ref<Note[]>([])
  const loading = ref(false)
  const saving = ref(false)
  const totalCount = ref(0)
  const totalPages = ref(0)

  /**
   * Whether the last read failed, so an empty feed can be told apart from a feed
   * that could not be read.
   *
   * WITHOUT THIS THE PANEL LIES. `loadForOwner` clears `items` before loading, so
   * a failed first read leaves it empty and the panel renders "No notes yet —
   * record what happened", which describes a record nobody has written about
   * rather than one whose notes did not arrive. Every failure reads that way: a
   * 500, a dropped connection, an expired session, or the request line growing
   * past Kestrel's 8 KB once a partner's roster is spread into the query string
   * (see `useContactRoster`).
   *
   * A boolean rather than the message, because `useApi` has already surfaced the
   * reason as a toast. What the panel is missing is not the text; it is knowing
   * that silence means failure.
   */
  const failed = ref(false)

  function emptyQuery(): NotesListParams {
    return { pageNumber: 1, pageSize: PAGE_SIZE }
  }

  const query = ref<NotesListParams>(emptyQuery())
  /** Which record the feed is showing — kept so a write can address the same owner. */
  const owner = ref<{ kind: NoteOwnerKind, id: string } | null>(null)

  /**
   * The related records the caller widened the feed to, kept for the same reason
   * `owner` is: a write reloads, and a reload that forgot them would quietly
   * narrow the feed back to the owner alone — the notes would still be there,
   * just no longer shown, which reads as the write having deleted them.
   *
   * It is NOT read by `create`: writing goes to the owner, never to a related
   * record. See that method.
   */
  const related = ref<Partial<Record<NoteOwnerKind, string[]>> | undefined>(undefined)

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
      const page = await api.get<NotePage>(NOTE_ROUTES.list, {
        // Only the owner filter this panel drives is ever set. The rest of
        // `NotesListParams` is modelled but unexposed, so nothing else can leak
        // into the query string.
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
      failed.value = false
    }
    catch {
      // useApi already surfaced the error; keep whatever we hold so a failed
      // page change doesn't wipe the feed the caller is reading.
      //
      // But record that it failed. On a page change there are rows to keep and
      // the flag rides along with them; on a first read `loadForOwner` has just
      // emptied `items`, so without this the panel cannot tell the empty it is
      // about to render from a partner nobody has written about.
      if (token === requestToken) failed.value = true
    }
    finally {
      // A superseded request must not clear the flag the newest one still owns.
      if (token === requestToken) loading.value = false
    }
  }

  /**
   * Loads one record's notes from a clean query, optionally widened to related
   * records the CALLER named.
   *
   * Rebuilt from `emptyQuery()` rather than mutated, which is what stops a
   * previous owner's filter surviving a switch between records — or between
   * owner KINDS, since one store serves all five. That matters more now: without
   * it, one partner's contact ids would follow the reader to the next partner.
   *
   * <strong>The widening is handed in, never discovered.</strong> This store
   * knows nothing about which records relate to which, and must not learn: the
   * endpoint ORs across the owner arrays it is given, so a store that went
   * looking for relationships would be inventing the reach that `note-api`
   * deliberately withholds from the server. The caller names ids; this forwards
   * them.
   *
   * Ids are merged rather than assigned per kind, so a caller naming related
   * records of the SAME kind as the owner widens the set instead of replacing
   * it. No surface does that today; the alternative is a silent overwrite.
   */
  function loadForOwner(
    kind: NoteOwnerKind,
    id: string,
    relatedOwners?: Partial<Record<NoteOwnerKind, string[]>>,
  ) {
    owner.value = { kind, id }
    related.value = relatedOwners

    const next: NotesListParams = { ...emptyQuery(), [NOTE_OWNER_FILTER[kind]]: [id] }

    for (const [relatedKind, relatedIds] of Object.entries(relatedOwners ?? {})) {
      if (!relatedIds?.length) continue
      const param = NOTE_OWNER_FILTER[relatedKind as NoteOwnerKind]
      next[param] = [...(next[param] ?? []), ...relatedIds]
    }

    query.value = next
    items.value = []
    failed.value = false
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
   * Writes a note against the owner the feed is showing, then reloads the first
   * page so it lands at the top.
   *
   * THE AUTHOR IS NOT SENT. The server takes it from the token — the same source
   * it compares against when deciding who may retract — so there is nothing here
   * to pass, and no way for this store to attribute a note to anyone else.
   */
  async function create(body: string, options?: NoteWriteOptions): Promise<StoreResult<Note>> {
    const current = owner.value
    if (!current) return fail('No record is selected')

    saving.value = true
    try {
      const api = useApi()
      const payload: CreateNotePayload = {
        body: body.trim(),
        // At most one owner — whichever the feed is showing is forced, the rest
        // are null. Built by the shared helper because the LIST store writes the
        // same five fields for a record the caller picked; two hand-written
        // copies are two chances to drift.
        ...noteOwnerIds(current.kind, current.id),
        isIncident: options?.isIncident ?? false,
        // Spread, so an absent follow-up contributes NO KEY. The endpoint reads
        // presence, not contents: `followUp: undefined` would serialise away
        // here but `followUp: {}` would be a 400, and the difference is easier
        // to keep right by never writing the key than by trusting the shape.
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
      // `related.value` carried through: a reload that dropped it would narrow the
      // feed back to the owner alone, which reads as the write having removed rows.
      await loadForOwner(current.kind, current.id, related.value)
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
   * Retracts a note and reloads. Author-only server-side; the control that calls
   * this is only offered on the caller's own notes, so the 403 path should not
   * be reachable from the UI.
   */
  async function retract(id: string): Promise<StoreResult<true>> {
    const current = owner.value
    saving.value = true
    try {
      const api = useApi()
      await api.del(NOTE_ROUTES.retract(id))
      if (current) await loadForOwner(current.kind, current.id, related.value)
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
    items,
    loading,
    saving,
    failed,
    totalCount,
    totalPages,
    query,
    owner,
    pageSize: PAGE_SIZE,
    loadForOwner,
    setPage,
    create,
    retract,
  }
})
