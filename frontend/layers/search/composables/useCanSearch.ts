import { SRM_ACCESS } from '~~/layers/shared/constants/srm-permissions'
import { SEARCH_ENTITY_TYPES } from '../types/search'
import { SEARCH_ENTITY_META } from '../constants/search-entities'

/**
 * Whether this reader can use global search at all: SRM access and read on at
 * least one searchable type. Without either, every answer would be "nothing",
 * so the button, the shortcut and the page are absent instead.
 */
export function useCanSearch() {
  const { hasPermission } = useMyAccess()
  const { canRead } = useSrmAccess()
  return computed(() =>
    hasPermission(SRM_ACCESS) && SEARCH_ENTITY_TYPES.some(t => canRead(SEARCH_ENTITY_META[t].resource!)),
  )
}

/** Route guard for `/search`: home for a reader who cannot search. */
export function searchPageGuard() {
  if (!useCanSearch().value) return navigateTo('/')
}
