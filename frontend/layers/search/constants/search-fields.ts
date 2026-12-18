import type { SearchValueSourceKind } from '../types/search'
import type { CatalogueKey } from '~~/layers/shared/types/catalogue'

/** What each filter field is called on screen. An unknown name shows as itself. */
export const SEARCH_FIELD_LABELS: Record<string, string> = {
  status: 'Status',
  priority: 'Priority',
  tag: 'Tag',
  country: 'Country',
  responsible: 'Responsible',
  partner: 'Partner',
  campaign: 'Campaign',
  project: 'Project',
  paused: 'Paused',
  blocked: 'Blocked',
  overdue: 'Overdue',
  due: 'Due date',
  updated: 'Updated',
  created: 'Created',
  recordType: 'Record type',
}

export const fieldLabel = (name: string) => SEARCH_FIELD_LABELS[name] ?? name

/** The condition column's words, per operator. */
export const SEARCH_OPERATOR_LABELS: Record<string, string> = {
  in: 'is any of',
  notIn: 'is none of',
  all: 'has all of',
  isEmpty: 'is empty',
  isNotEmpty: 'is set',
  is: 'is',
  between: 'is between',
  before: 'is before',
  after: 'is after',
}

export const operatorLabel = (op: string) => SEARCH_OPERATOR_LABELS[op] ?? op

/** Operators that take no values. */
export const VALUELESS_OPERATORS = new Set(['isEmpty', 'isNotEmpty'])

/** How many values an operator takes: exactly one or two for dates and booleans, else 1..50. */
export function valueArity(kind: SearchValueSourceKind, op: string): number | 'many' {
  if (VALUELESS_OPERATORS.has(op)) return 0
  if (op === 'between') return 2
  if (op === 'before' || op === 'after' || op === 'is' || kind === 'boolean') return 1
  return 'many'
}

/**
 * `/search/fields` names a catalogue by its route segment; the catalogue
 * directory store by its key. Only the catalogues a search field uses.
 */
export const SEARCH_CATALOGUE_KEYS: Record<string, CatalogueKey> = {
  'tags': 'tag',
  'countries': 'country',
  'partner-types': 'partnerType',
  'campaign-types': 'campaignType',
  'project-types': 'projectType',
  'task-types': 'taskType',
  'document-types': 'documentType',
}
