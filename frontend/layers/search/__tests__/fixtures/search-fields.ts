import type { SearchField, SearchFieldsResponse } from '../../types/search'

const vs = (kind: SearchField['valueSource']['kind'], o: Partial<SearchField['valueSource']> = {}): SearchField['valueSource'] =>
  ({ kind, catalogue: null, catalogues: null, entityType: null, values: null, allowsMe: false, ...o })

const ALL = ['Partners', 'Contacts', 'Campaigns', 'Projects', 'Tasks', 'Notes', 'Documents'] as const

/** `GET /search/fields`, as task-11-report.md shows it (abridged to the fields the tests use). */
export const FIELDS: SearchFieldsResponse = {
  fields: [
    { name: 'status', operators: ['in', 'notIn'], applicableTypes: ['Partners', 'Contacts', 'Campaigns', 'Projects', 'Tasks'], valueSource: vs('status'), isAncestry: false },
    { name: 'priority', operators: ['in', 'notIn'], applicableTypes: ['Projects', 'Tasks'], valueSource: vs('enum', { values: [{ key: 'Low', displayName: 'Low' }, { key: 'High', displayName: 'High' }] }), isAncestry: false },
    { name: 'tag', operators: ['in', 'all', 'notIn'], applicableTypes: [...ALL], valueSource: vs('catalogue', { catalogue: 'tags' }), isAncestry: false },
    { name: 'country', operators: ['in', 'notIn'], applicableTypes: ['Partners', 'Contacts', 'Campaigns', 'Projects'], valueSource: vs('catalogue', { catalogue: 'countries' }), isAncestry: false },
    { name: 'responsible', operators: ['in', 'notIn', 'isEmpty', 'isNotEmpty'], applicableTypes: ['Campaigns', 'Projects', 'Tasks', 'Notes', 'Documents'], valueSource: vs('user', { allowsMe: true }), isAncestry: false },
    { name: 'partner', operators: ['in', 'notIn'], applicableTypes: ['Contacts', 'Projects', 'Tasks', 'Notes', 'Documents'], valueSource: vs('entity', { entityType: 'Partners' }), isAncestry: true },
    { name: 'overdue', operators: ['is'], applicableTypes: ['Tasks'], valueSource: vs('boolean'), isAncestry: false },
    { name: 'due', operators: ['between', 'before', 'after'], applicableTypes: ['Tasks'], valueSource: vs('date'), isAncestry: false },
    { name: 'updated', operators: ['between', 'before', 'after'], applicableTypes: [...ALL], valueSource: vs('date'), isAncestry: false },
  ],
  statuses: [
    { entityType: 'Partners', statuses: [{ key: 'Draft', displayName: 'Draft' }, { key: 'Active', displayName: 'Active' }] },
    { entityType: 'Contacts', statuses: [{ key: 'Active', displayName: 'Active' }, { key: 'Inactive', displayName: 'Inactive' }] },
    { entityType: 'Projects', statuses: [{ key: 'Draft', displayName: 'Draft' }, { key: 'InProgress', displayName: 'In Progress' }] },
  ],
}
