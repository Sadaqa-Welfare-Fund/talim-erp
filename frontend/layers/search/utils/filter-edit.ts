import type { SearchCondition, SearchFieldCondition, SearchFilter, SearchFilterValue } from '../types/search'

/**
 * Small, pure edits of a filter tree, shared by the facet panel and the filter
 * builder. The backend's limits are mirrored here so a control can disable
 * itself instead of earning a 400: at most 20 field conditions in the whole
 * tree, at most 50 values per condition, one level of groups.
 */

export const MAX_FIELD_CONDITIONS = 20
export const MAX_VALUES = 50

const isField = (c: SearchCondition): c is SearchFieldCondition => 'field' in c

/** Field conditions in the whole tree (groups counted through). */
export function countFieldConditions(filter: SearchFilter | null): number {
  if (!filter) return 0
  return filter.conditions.reduce((n, c) => n + (isField(c) ? 1 : countFieldConditions(c.group)), 0)
}

/** The top-level `in` condition on `field`, when the top level is an "all". */
function topIn(filter: SearchFilter | null, field: string): SearchFieldCondition | undefined {
  if (!filter || filter.match !== 'all') return undefined
  return filter.conditions.find((c): c is SearchFieldCondition => isField(c) && c.field === field && c.operator === 'in')
}

/** True when a top-level "all" filter already holds `value` in its `field in […]` condition. */
export function hasTopLevelValue(filter: SearchFilter | null, field: string, value: SearchFilterValue): boolean {
  return topIn(filter, field)?.values.includes(value) ?? false
}

/** Whether `toggleTopLevelValue` can apply (removing is always possible). */
export function canToggleTopLevelValue(filter: SearchFilter | null, field: string, value: SearchFilterValue): boolean {
  if (hasTopLevelValue(filter, field, value)) return true
  if (!filter) return true
  if (filter.match === 'any') {
    // Wrapping the "any" in a group keeps the narrowing meaning; impossible if it already holds one.
    return filter.conditions.every(isField) && countFieldConditions(filter) < MAX_FIELD_CONDITIONS
  }
  const existing = topIn(filter, field)
  if (existing) return existing.values.length < MAX_VALUES
  return countFieldConditions(filter) < MAX_FIELD_CONDITIONS
}

/**
 * Adds `value` to the filter as "and `field` is any of […]" (joining the
 * field's existing top-level `in` condition), or takes it out again. An "any"
 * filter is wrapped in a group first, so the addition narrows like every facet
 * tick. Returns the same object when the edit is not allowed; null when the
 * last condition goes.
 */
export function toggleTopLevelValue(filter: SearchFilter | null, field: string, value: SearchFilterValue): SearchFilter | null {
  if (!canToggleTopLevelValue(filter, field, value)) return filter
  const fresh: SearchFieldCondition = { field, operator: 'in', values: [value] }
  if (!filter) return { match: 'all', conditions: [fresh] }
  if (filter.match === 'any') return { match: 'all', conditions: [{ group: filter }, fresh] }

  const existing = topIn(filter, field)
  if (!existing) return { ...filter, conditions: [...filter.conditions, fresh] }

  const values = existing.values.includes(value)
    ? existing.values.filter(v => v !== value)
    : [...existing.values, value]
  const conditions = values.length
    ? filter.conditions.map(c => (c === existing ? { ...existing, values } : c))
    : filter.conditions.filter(c => c !== existing)
  return conditions.length ? { ...filter, conditions } : null
}

// ── Tree edits (the filter builder) ──────────────────────────────────────────

/** Where a new condition goes: the main filters, a new group, or the group at that top-level index. */
export type FilterTarget = 'main' | 'new' | number

/** Appends `condition` at `target`. A new group matches "any": an "or" between fields is what groups are for. */
export function addCondition(filter: SearchFilter | null, target: FilterTarget, condition: SearchFieldCondition): SearchFilter {
  const base: SearchFilter = filter ?? { match: 'all', conditions: [] }
  if (target === 'main') return { ...base, conditions: [...base.conditions, condition] }
  if (target === 'new') return { ...base, conditions: [...base.conditions, { group: { match: 'any', conditions: [condition] } }] }
  return {
    ...base,
    conditions: base.conditions.map((c, i) =>
      i === target && 'group' in c ? { group: { ...c.group, conditions: [...c.group.conditions, condition] } } : c),
  }
}

/**
 * Removes the top-level condition `index` (a whole group, if it is one), or
 * the condition `inner` inside that group. A group left empty goes too; null
 * when nothing is left.
 */
export function removeCondition(filter: SearchFilter | null, index: number, inner?: number): SearchFilter | null {
  if (!filter) return null
  const conditions = filter.conditions.flatMap((c, i): SearchCondition[] => {
    if (i !== index) return [c]
    if (inner === undefined || !('group' in c)) return []
    const rest = c.group.conditions.filter((_, j) => j !== inner)
    return rest.length ? [{ group: { ...c.group, conditions: rest } }] : []
  })
  return conditions.length ? { ...filter, conditions } : null
}

/** Sets all/any on the main filters, or on the group at top-level `index`. */
export function setMatch(filter: SearchFilter, match: SearchFilter['match'], index?: number): SearchFilter {
  if (index === undefined) return { ...filter, match }
  return {
    ...filter,
    conditions: filter.conditions.map((c, i) => (i === index && 'group' in c ? { group: { ...c.group, match } } : c)),
  }
}
