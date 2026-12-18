import type { CatalogueItem, CatalogueKey, CatalogueMap } from '../types/catalogue'

/**
 * The least a held reference has to be for `optionsWith` to keep it visible.
 *
 * Read models embed references in more than one shape: some are full catalogue
 * items, some are `{ id, name }` alone. Only these two fields are ever read
 * here, so asking for more would make the narrower call sites invent values.
 */
type HeldRef = { id: string, name: string, code?: string | null }

/**
 * useCataloguesStore — the single reusable surface for SRM reference data
 * (`GET /api/srm/catalogues`), consumed by every domain's forms and detail
 * pages. Loads on demand by type (mirroring the endpoint's `?types=` filter),
 * caches in memory, and de-duplicates overlapping in-flight requests so N
 * pickers mounting together collapse into one HTTP call.
 *
 * Consumers bind `options(type)` to a USelect / USelectMenu
 * (`value-key="id" label-key="name"`) and use `resolve(type, id)` to render a
 * stored id as its display name.
 */

/** Backend route. Inlined (shared cannot import a Settings/SRM layer). */
const CATALOGUES_ROUTE = '/api/srm/catalogues' as const

/**
 * Appended to a value the directory no longer offers — see `optionsWith`.
 *
 * A constant rather than an inline string: one wording, and one place to change
 * it if "absent from the directory" ever stops meaning "retired".
 */
export const RETIRED_SUFFIX = '(retired)' as const

export const useCataloguesStore = defineStore('catalogues', () => {
  const map = ref<CatalogueMap>({})
  const loading = ref(false)

  // Per-type in-flight promises: a type being fetched shares one promise across
  // concurrent callers. Cleared in `finally`. A single fetch may cover several
  // types, so those types all point at the same promise.
  const inflight = new Map<CatalogueKey, Promise<void>>()
  // Dedup slot for the load-all (no types) request.
  let allInflight: Promise<void> | null = null

  /** Issue one request for `types` (or all when undefined) and merge the result. */
  async function fetchTypes(types?: CatalogueKey[]): Promise<void> {
    loading.value = true
    try {
      const api = useApi()
      const params = types && types.length ? { types: types.join(',') } : undefined
      const res = await api.get<CatalogueMap>(CATALOGUES_ROUTE, params)
      // Merge so a partial load never drops previously cached catalogues.
      map.value = { ...map.value, ...res }
    }
    catch {
      // useApi already surfaced a toast / handled auth. Swallow so a page's
      // onMounted isn't broken; affected catalogues stay empty and pickers
      // render empty instead of crashing.
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Ensure the requested catalogue `types` are loaded. Fetches only the types
   * not already cached (unless `force`) in a single `?types=` request, and
   * shares any in-flight request for the same type. Passing no `types` loads
   * every catalogue the endpoint returns.
   */
  async function ensureLoaded(
    types?: CatalogueKey[],
    opts?: { force?: boolean },
  ): Promise<void> {
    if (!types) {
      if (allInflight) return allInflight
      const run = fetchTypes(undefined).finally(() => {
        allInflight = null
      })
      allInflight = run
      return run
    }

    const force = opts?.force ?? false
    // Types that still need data: uncached, or every requested type when forcing.
    const needed = types.filter((t) => force || map.value[t] === undefined)
    // Of those, the ones not already covered by an in-flight request.
    const toFetch = force ? needed : needed.filter((t) => !inflight.has(t))

    const awaits: Promise<void>[] = []
    // Join in-flight requests for needed types we're not re-fetching.
    if (!force) {
      for (const t of needed) {
        const existing = inflight.get(t)
        if (existing && !toFetch.includes(t)) awaits.push(existing)
      }
    }

    if (toFetch.length > 0) {
      const run = fetchTypes(toFetch).finally(() => {
        for (const t of toFetch) {
          if (inflight.get(t) === run) inflight.delete(t)
        }
      })
      for (const t of toFetch) inflight.set(t, run)
      awaits.push(run)
    }

    await Promise.all(awaits)
  }

  /** Option list for a catalogue, ready to bind to a select. `[]` when unloaded. */
  function options(type: CatalogueKey): CatalogueItem[] {
    return map.value[type] ?? []
  }

  /**
   * Option list for a catalogue PLUS whatever the given record already holds.
   *
   * WHY IT EXISTS. The directory returns ACTIVE rows only — that is the whole
   * reason the curation screen reads a different endpoint. So a record written
   * before a row was retired holds a value `options()` will not carry, the
   * select finds no match, and it shows the value's BARE ID. The field then
   * reads as an unrecognisable code while the form state still holds the
   * value: validation passes, saving untouched preserves it, and a user who
   * "fixes" the odd entry silently replaces a value they never meant to touch
   * — on a full-replace write, in a form they opened to edit something else.
   *
   * `options()` answers what may be CHOSEN. This answers what a record HOLDS.
   * Create forms and list filters want the first; anything seeded from an
   * existing record wants this one.
   *
   * IT TAKES THE REFERENCE, NOT AN ID, and it has to: the retired row is absent
   * from the directory, so this store cannot name it. The record can — every
   * read model in this app carries its catalogue references as `{ id, name }`.
   * An id-only signature would force a GUID into the label, which is the exact
   * outcome this exists to prevent.
   *
   * ⚠ IT READS `map` DIRECTLY, NEVER `options()`. An unloaded type has no key;
   * a loaded one has an array; `options()` collapses both to `[]`. Deciding
   * "the directory lacks this value" from an empty list would mark EVERY stored
   * value in the app as retired for as long as the first request is in flight —
   * on every form, on every first paint. While the type is unknown this returns
   * the list untouched.
   *
   * "ABSENT" IS READ AS "RETIRED", and that is an inference. The directory's
   * only exclusion rule today is retirement. If it ever gains a second one —
   * scoping by module, say — the marker becomes a guess, and this comment is
   * where to start.
   */
  /**
   * `HeldRef` rather than `CatalogueItem`: this only ever reads `id` and `name`,
   * and several read models embed a reference that carries neither `code` nor
   * `parentId` (a document's type, a task's owner). Demanding the full item
   * would force those call sites to fabricate fields the wire never sent.
   */
  function optionsWith(
    type: CatalogueKey,
    current?: HeldRef | HeldRef[] | null,
  ): CatalogueItem[] {
    const loaded = map.value[type]
    // Unknown, not empty: say nothing until the directory has answered.
    if (!loaded) return options(type)
    if (!current) return loaded

    const held = Array.isArray(current) ? current : [current]
    const missing = held.filter((item) => item && !loaded.some((o) => o.id === item.id))
    if (!missing.length) return loaded

    // The marker rides on the LABEL only. `id` is untouched, so nothing about
    // the submitted payload changes. `code` defaults to null for a held
    // reference that never carried one.
    return [
      ...loaded,
      ...missing.map((item) => ({ code: null, ...item, name: `${item.name} ${RETIRED_SUFFIX}` })),
    ]
  }

  /**
   * Option list for a list FILTER: the directory plus every selected id it no longer offers.
   *
   * A filter holds bare ids, so `optionsWith` cannot be fed directly — the name has to come from somewhere. A tag
   * retired while it sits selected, or arriving through a shared link, is absent from the directory; without this
   * the select has no label for it and it cannot be deselected on its own. `seen` is whatever references the page
   * already holds (the rows on screen): with an AND tag filter every row carries every selected tag, so a
   * non-empty page always names them. An id nothing can name is labelled generically rather than as a GUID.
   */
  function optionsForFilter(type: CatalogueKey, selectedIds: string[], seen: HeldRef[]): CatalogueItem[] {
    return optionsWith(
      type,
      selectedIds.map((id) => seen.find((ref) => ref.id === id) ?? { id, name: 'Unknown' }),
    )
  }

  /** Resolve a catalogue id to its display name; falls back to the id itself. */
  function resolve(type: CatalogueKey, id: string): string {
    return map.value[type]?.find((item) => item.id === id)?.name ?? id
  }

  /**
   * Forget one catalogue, so the next consumer refetches it.
   *
   * EXISTS FOR THE CURATION SCREEN, and it is what makes that screen true rather
   * than merely working. This cache is what every `<select>` in the app reads
   * from, and it de-duplicates in-flight requests precisely so twenty pickers
   * cost one call — which also means it never learns that a catalogue changed.
   *
   * Retire a country in System Settings, open the partner form, and the retired
   * country is still offered. Until the page is reloaded it looks like a backend
   * fault, and it is a cache nobody told.
   *
   * ONE KEY, never the whole map. Dropping everything would refetch twenty
   * catalogues because one tag was renamed.
   *
   * An in-flight request for this type is cleared too: it was issued against the
   * old data and would repopulate what was just dropped.
   */
  function invalidate(type: CatalogueKey): void {
    // Rebuilt without the key rather than `delete`d from it. A dynamic delete is
    // banned by lint, and replacing the ref's value is the better shape anyway:
    // reactivity tracks the assignment without relying on deep-mutation
    // interception.
    const { [type]: _dropped, ...rest } = map.value
    map.value = rest
    inflight.delete(type)
  }

  return { map, loading, ensureLoaded, options, optionsWith, optionsForFilter, resolve, invalidate }
})
