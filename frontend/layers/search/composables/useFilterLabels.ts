import { useSearchStore } from '../stores/useSearchStore'

/**
 * Names for the ids a filter holds: what search has seen (facets, picks) over
 * the tags and countries the catalogue directory already holds. A value
 * neither knows prints as itself.
 */
export function useFilterLabels() {
  const search = useSearchStore()
  const catalogues = useCataloguesStore()
  return computed<Record<string, string>>(() => {
    const out: Record<string, string> = {}
    for (const key of ['tag', 'country'] as const) for (const i of catalogues.options(key)) out[i.id] = i.name
    return { ...out, ...search.labels }
  })
}
