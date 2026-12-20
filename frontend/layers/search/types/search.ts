/**
 * Global search wire types, hand-written mirrors of the backend contracts in
 * `Talim.Erp.ApiContracts/Srm/{Requests,Responses}/Search*.cs`. Nothing here is
 * generated, so a backend change means an edit here.
 */

/** The backend `SrmModule` names, spelled exactly. */
export const SEARCH_ENTITY_TYPES = [
  'Partners',
  'Contacts',
  'Campaigns',
  'Projects',
  'Tasks',
  'Notes',
  'Documents',
] as const

export type SearchEntityType = (typeof SEARCH_ENTITY_TYPES)[number]

export type SearchSort = 'relevance' | 'updated'

/** A hit's most specific readable ancestor. `name` is null when it could not be resolved; the link is kept. */
export interface SearchParent {
  entityType: SearchEntityType
  entityId: string
  name: string | null
}

export interface SearchResponsible {
  id: string
  name: string
}

/** `excerpt` is set for Notes and Documents only (plain text; the client highlights the query). */
export interface SearchHit {
  entityType: SearchEntityType
  entityId: string
  title: string
  code: string | null
  excerpt: string | null
  status: string | null
  statusDisplayName: string | null
  parent: SearchParent | null
  responsible: SearchResponsible | null
  updatedOnUtc: string
}

// ── GET /api/srm/search/quick ────────────────────────────────────────────────

export interface QuickSearchGroup {
  entityType: SearchEntityType
  /** Total hits of this type for the query, beyond the `items` shown. */
  count: number
  items: SearchHit[]
}

export interface QuickSearchResponse {
  groups: QuickSearchGroup[]
  total: number
}

// ── POST /api/srm/search ─────────────────────────────────────────────────────

export interface SearchTypeFacet {
  key: SearchEntityType
  count: number
}

export interface SearchStatusFacet {
  key: string
  displayName: string
  count: number
}

/** A labelled bucket (tag, country, responsible user): `id` is usable as the matching filter value. */
export interface SearchRefFacet {
  id: string
  name: string
  count: number
}

export interface SearchFacets {
  /** Ignores the type selection: what each type would contribute. */
  types: SearchTypeFacet[]
  /** Absent unless exactly one type is selected and it has statuses. */
  status?: SearchStatusFacet[]
  tags: SearchRefFacet[]
  countries: SearchRefFacet[]
  responsible: SearchRefFacet[]
}

export interface SearchResponse {
  items: SearchHit[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
  facets: SearchFacets
  /** Requested types dropped because the caller may not read them. */
  ignoredTypes: string[]
}

/** A filter value: ids, status names, `yyyy-MM-dd` days or `me` as strings; JSON booleans for `is`. */
export type SearchFilterValue = string | boolean

export interface SearchFieldCondition {
  field: string
  operator: string
  values: SearchFilterValue[]
}

export interface SearchGroupCondition {
  group: SearchFilter
}

export type SearchCondition = SearchFieldCondition | SearchGroupCondition

/** `match`: all = AND, any = OR. `conditions` is non-empty; one level of groups at most, 20 field conditions in all. */
export interface SearchFilter {
  match: 'all' | 'any'
  conditions: SearchCondition[]
}

/** Body of `POST /api/srm/search`. Every member is optional; an unknown member is a 400, so omit unset ones. */
export interface SearchRequest {
  q?: string
  types?: SearchEntityType[]
  sort?: SearchSort
  pageNumber?: number
  pageSize?: number
  filter?: SearchFilter
}

// ── GET /api/srm/search/fields ───────────────────────────────────────────────

export type SearchValueSourceKind =
  | 'status'
  | 'enum'
  | 'catalogue'
  | 'user'
  | 'entity'
  | 'boolean'
  | 'date'

export interface SearchEnumValue {
  key: string
  displayName: string
}

export interface SearchTypeCatalogue {
  entityType: SearchEntityType
  /** The segment under `/api/srm/catalogues/`. */
  catalogue: string
}

export interface SearchValueSource {
  kind: SearchValueSourceKind
  /** `catalogue` kind: one catalogue for every applicable type. */
  catalogue: string | null
  /** `catalogue` kind: a catalogue per type. */
  catalogues: SearchTypeCatalogue[] | null
  /** `entity` kind: the type whose record ids are the values. */
  entityType: SearchEntityType | null
  /** `enum` kind. */
  values: SearchEnumValue[] | null
  /** `user` kind: `me` is also accepted. */
  allowsMe: boolean
}

export interface SearchField {
  name: string
  operators: string[]
  applicableTypes: SearchEntityType[]
  valueSource: SearchValueSource
  /** Matches anything under the given record. */
  isAncestry: boolean
}

export interface SearchTypeStatuses {
  entityType: SearchEntityType
  statuses: SearchEnumValue[]
}

export interface SearchFieldsResponse {
  fields: SearchField[]
  statuses: SearchTypeStatuses[]
}
