import { describe, expect, it } from 'vitest'
import { addCondition, removeCondition, setMatch } from '../utils/filter-edit'
import type { SearchFieldCondition, SearchFilter } from '../types/search'

const c = (field: string, v = 'x'): SearchFieldCondition => ({ field, operator: 'in', values: [v] })

describe('addCondition', () => {
  it('to the main filters, from nothing and onto an existing tree', () => {
    const one = addCondition(null, 'main', c('tag'))
    expect(one).toEqual({ match: 'all', conditions: [c('tag')] })
    expect(addCondition(one, 'main', c('country'))?.conditions).toEqual([c('tag'), c('country')])
  })

  it('to a new group, which matches any by default', () => {
    expect(addCondition({ match: 'all', conditions: [c('tag')] }, 'new', c('country'))).toEqual({
      match: 'all',
      conditions: [c('tag'), { group: { match: 'any', conditions: [c('country')] } }],
    })
  })

  it('into an existing group, by its index', () => {
    const f: SearchFilter = { match: 'all', conditions: [c('tag'), { group: { match: 'any', conditions: [c('country')] } }] }
    expect(addCondition(f, 1, c('responsible', 'me'))?.conditions[1]).toEqual({ group: { match: 'any', conditions: [c('country'), c('responsible', 'me')] } })
  })
})

describe('removeCondition / setMatch', () => {
  const f: SearchFilter = { match: 'all', conditions: [c('tag'), { group: { match: 'any', conditions: [c('country'), c('responsible')] } }] }

  it('removes a top-level condition, a grouped one, and a group that empties', () => {
    expect(removeCondition(f, 0)?.conditions).toEqual([f.conditions[1]])
    expect(removeCondition(f, 1, 0)?.conditions[1]).toEqual({ group: { match: 'any', conditions: [c('responsible')] } })
    const lone = removeCondition(removeCondition(f, 1, 0), 1, 0)
    expect(lone).toEqual({ match: 'all', conditions: [c('tag')] })
    expect(removeCondition(lone, 0)).toBeNull()
  })

  it('removes a whole group', () => {
    expect(removeCondition(f, 1)).toEqual({ match: 'all', conditions: [c('tag')] })
  })

  it('switches all/any on the main filters or a group', () => {
    expect(setMatch(f, 'any').match).toBe('any')
    expect((setMatch(f, 'all', 1).conditions[1] as { group: SearchFilter }).group.match).toBe('all')
  })
})
