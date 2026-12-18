import { SEARCH_ENTITY_TYPES, type SearchCondition, type SearchEntityType, type SearchFilter, type SearchSort } from '../types/search'

/**
 * The `/search` page's URL, shared by everything that links to it (the palette
 * now, the page itself when it syncs its state). `q`, `types` (comma-joined),
 * `sort` and `page` (only past the first) are plain params; the filter tree
 * travels as compact JSON in one `filter` param, which survives a reload and a
 * pasted link unchanged.
 */

export const SEARCH_PAGE_PATH = '/search'

export function encodeSearchFilter(filter: SearchFilter): string {
  return JSON.stringify(filter)
}

function isCondition(c: unknown): c is SearchCondition {
  if (!c || typeof c !== 'object') return false
  if ('group' in c) return isFilter((c as { group: unknown }).group)
  const f = c as { field?: unknown, operator?: unknown, values?: unknown }
  return typeof f.field === 'string' && typeof f.operator === 'string' && Array.isArray(f.values)
}

function isFilter(f: unknown): f is SearchFilter {
  if (!f || typeof f !== 'object') return false
  const { match, conditions } = f as { match?: unknown, conditions?: unknown }
  return (match === 'all' || match === 'any')
    && Array.isArray(conditions) && conditions.length > 0 && conditions.every(isCondition)
}

/**
 * The filter a `filter` query param holds, or null for anything else: a
 * missing or repeated param, broken JSON, or a shape the request would reject.
 * A hand-edited URL loses its filter rather than the page.
 */
export function decodeSearchFilter(raw: unknown): SearchFilter | null {
  if (typeof raw !== 'string' || !raw) return null
  try {
    const parsed: unknown = JSON.parse(raw)
    return isFilter(parsed) ? parsed : null
  }
  catch {
    return null
  }
}

/** Records carrying the tag `id`. */
export function tagFilter(id: string): SearchFilter {
  return { match: 'all', conditions: [{ field: 'tag', operator: 'in', values: [id] }] }
}

export interface SearchPageState {
  q?: string
  types?: readonly SearchEntityType[]
  filter?: SearchFilter | null
  /** Unset means the backend's default (relevance with a query, else updated). */
  sort?: SearchSort | null
  /** One-based; written only past the first page. */
  page?: number
}

/** A route to `/search` with every unset part omitted. */
export function searchPageLocation(state: SearchPageState): { path: string, query: Record<string, string> } {
  const query: Record<string, string> = {}
  const q = state.q?.trim()
  if (q) query.q = q
  if (state.types?.length) query.types = state.types.join(',')
  if (state.filter) query.filter = encodeSearchFilter(state.filter)
  if (state.sort) query.sort = state.sort
  if (state.page && state.page > 1) query.page = String(state.page)
  return { path: SEARCH_PAGE_PATH, query }
}

/** The page state a `/search` URL holds, every part defaulted. */
export interface ParsedSearchPageQuery {
  q: string
  types: SearchEntityType[]
  sort: SearchSort | null
  page: number
  filter: SearchFilter | null
}

/**
 * Reads `/search`'s query back into state: the inverse of `searchPageLocation`.
 * A repeated or malformed param falls back to its default; unknown types are
 * dropped, duplicates kept once, in the order written.
 */
export function parseSearchPageQuery(query: Record<string, unknown>): ParsedSearchPageQuery {
  const one = (v: unknown) => (typeof v === 'string' ? v : '')
  const types = one(query.types).split(',').filter((t): t is SearchEntityType =>
    (SEARCH_ENTITY_TYPES as readonly string[]).includes(t))
  const sort = one(query.sort)
  const page = Number(one(query.page))
  return {
    q: one(query.q),
    types: [...new Set(types)],
    sort: sort === 'relevance' || sort === 'updated' ? sort : null,
    page: Number.isInteger(page) && page > 1 ? page : 1,
    filter: decodeSearchFilter(query.filter),
  }
}
