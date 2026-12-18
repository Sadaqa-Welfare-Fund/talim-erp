import type { SearchEntityType, SearchFieldsResponse, SearchFilter, SearchFilterValue } from '../types/search'
import { searchEntityMeta } from '../constants/search-entities'
import { fieldLabel } from '../constants/search-fields'

/**
 * The filter tree as one plain sentence ("Reads as"), so the reader can check
 * what all/any and the groups actually mean:
 *
 *   Type is Partners or Projects and status is Active or Draft and tag
 *   includes WASH and ( country is Kenya or responsible is me )
 *
 * `labels` names ids (tags, countries, users, records); a value it does not
 * know is shown as itself. Statuses and enums are named from the field
 * registry, booleans read yes/no, days read DD/MM/YYYY like the rest of the app.
 */

/** `yyyy-MM-dd` → `dd/MM/yyyy`; anything else unchanged. */
function day(value: string): string {
  const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value)
  return m ? `${m[3]}/${m[2]}/${m[1]}` : value
}

/** One value of `field`, in words. */
export function valueLabel(field: string, value: SearchFilterValue, registry: SearchFieldsResponse, labels: Record<string, string>): string {
  if (typeof value === 'boolean') return value ? 'yes' : 'no'
  if (value === 'me') return 'me'
  const meta = registry.fields.find(f => f.name === field)
  const kind = meta?.valueSource.kind
  if (kind === 'status') {
    const at = value.indexOf(':')
    if (at >= 0) {
      const type = value.slice(0, at)
      const key = value.slice(at + 1)
      const name = registry.statuses.find(s => s.entityType === type)?.statuses.find(s => s.key === key)?.displayName ?? key
      return `${name} (${searchEntityMeta(type).plural})`
    }
    for (const s of registry.statuses) {
      const hit = s.statuses.find(x => x.key === value)
      if (hit) return hit.displayName
    }
    return value
  }
  if (kind === 'enum') return meta?.valueSource.values?.find(v => v.key === value)?.displayName ?? value
  if (kind === 'date') return day(value)
  return labels[value] ?? value
}

/** "is" / "includes" / … for one field and operator. */
function phrase(field: string, op: string): string {
  const multi = field === 'tag'
  switch (op) {
    case 'in': return multi ? 'includes' : 'is'
    case 'notIn': return multi ? 'excludes' : 'is not'
    case 'all': return 'includes all of'
    case 'isEmpty': return 'is empty'
    case 'isNotEmpty': return 'is set'
    case 'between': return 'is between'
    case 'before': return 'is before'
    case 'after': return 'is after'
    default: return op
  }
}

function conditionText(filter: SearchFilter, registry: SearchFieldsResponse, labels: Record<string, string>): string[] {
  return filter.conditions.map((c) => {
    if ('group' in c) {
      const inner = conditionText(c.group, registry, labels).join(` ${c.group.match === 'all' ? 'and' : 'or'} `)
      return `( ${inner} )`
    }
    const name = fieldLabel(c.field).toLowerCase()
    const words = c.values.map(v => valueLabel(c.field, v, registry, labels))
    const op = phrase(c.field, c.operator)
    if (c.operator === 'isEmpty' || c.operator === 'isNotEmpty') return `${name} ${op}`
    if (c.operator === 'between') return `${name} ${op} ${words[0] ?? ''} and ${words[1] ?? ''}`
    return `${name} ${op} ${words.join(c.operator === 'all' ? ' and ' : ' or ')}`
  })
}

export function readsAs(
  filter: SearchFilter | null,
  registry: SearchFieldsResponse,
  labels: Record<string, string> = {},
  types: readonly SearchEntityType[] = [],
): string {
  const parts: string[] = []
  if (types.length) parts.push(`type is ${types.map(t => searchEntityMeta(t).plural).join(' or ')}`)
  let text = parts.join('')
  if (filter) {
    const body = conditionText(filter, registry, labels).join(` ${filter.match === 'all' ? 'and' : 'or'} `)
    // With types, an "any" tree is one clause beside them: the types always narrow.
    text = text
      ? `${text} and ${filter.match === 'any' && filter.conditions.length > 1 ? `( ${body} )` : body}`
      : body
  }
  return text ? text.charAt(0).toUpperCase() + text.slice(1) : ''
}
