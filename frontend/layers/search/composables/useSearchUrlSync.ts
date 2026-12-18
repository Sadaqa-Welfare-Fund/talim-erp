import { useSearchStore } from '../stores/useSearchStore'

/** Same keys, same string values: two `/search` queries that mean the same state. */
function sameQuery(a: Record<string, unknown>, b: Record<string, unknown>): boolean {
  const ka = Object.keys(a).filter(k => a[k] !== undefined)
  const kb = Object.keys(b).filter(k => b[k] !== undefined)
  return ka.length === kb.length && ka.every(k => a[k] === b[k])
}

/**
 * Keeps `/search`'s address bar and `useSearchStore` in step, both ways:
 * - `load()` reads the URL into the store and asks (the page's mount);
 * - every request the store sends replaces the URL with its state, so a
 *   reload or a pasted link lands on the same results (no history entry per
 *   keystroke or page);
 * - a navigation to a different `/search` URL while on the page (the ⌘K
 *   palette, the back button) is read in and asked once; the store's own
 *   replacements are recognised and ignored.
 */
export function useSearchUrlSync() {
  const store = useSearchStore()
  const route = useRoute()
  const router = useRouter()

  watch(() => store.requestedQuery, (query) => {
    if (query && !sameQuery(route.query, query)) void router.replace({ query })
  })

  watch(() => route.query, (query) => {
    if (store.requestedQuery && sameQuery(query, store.requestedQuery)) return
    store.fromQuery(query)
    void store.fetch()
  })

  function load(): Promise<void> {
    store.fromQuery(route.query)
    return store.fetch()
  }

  return { load }
}
