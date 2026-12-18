import type { RouteLocationRaw } from 'vue-router'
import { TASK_PAGES } from '~~/layers/tasks/constants/task-routes'
import type { SearchEntityType } from '../types/search'

/** Where a record of each type opens. Notes and Documents have no detail page, hence no entry. */
const DETAIL: Partial<Record<SearchEntityType, (id: string) => string>> = {
  Partners: (id) => `/partners/${id}`,
  Contacts: (id) => `/contacts/${id}`,
  Campaigns: (id) => `/campaigns/${id}`,
  Projects: (id) => `/projects/${id}`,
  Tasks: (id) => TASK_PAGES.selected(id),
}

/**
 * Where a hit opens. A note or document has no page of its own, so it opens its
 * parent record (the backend already picked the first one the caller may read),
 * else the module's list.
 */
export function searchHitLink(hit: {
  entityType: string
  entityId: string
  parent?: { entityType: string; entityId: string } | null
}): RouteLocationRaw {
  const own = DETAIL[hit.entityType as SearchEntityType]
  if (own) return own(hit.entityId)
  const viaParent = hit.parent ? DETAIL[hit.parent.entityType as SearchEntityType] : undefined
  if (viaParent && hit.parent) return viaParent(hit.parent.entityId)
  if (hit.entityType === 'Documents') return '/documents'
  return hit.entityType === 'Notes' ? '/notes' : '/search'
}
