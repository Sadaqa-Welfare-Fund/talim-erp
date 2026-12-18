import { describe, expect, it } from 'vitest'
import { canToggleTopLevelValue, countFieldConditions, hasTopLevelValue, toggleTopLevelValue } from '../utils/filter-edit'
import type { SearchFilter } from '../types/search'

describe('toggleTopLevelValue', () => {
  it('starts a filter from nothing', () => {
    expect(toggleTopLevelValue(null, 'tag', 't1')).toEqual({ match: 'all', conditions: [{ field: 'tag', operator: 'in', values: ['t1'] }] })
  })

  it('adds a value to the field\'s existing "in" condition (any of them), and removes it again', () => {
    const one = toggleTopLevelValue(null, 'tag', 't1')
    const two = toggleTopLevelValue(one, 'tag', 't2')
    expect(two).toEqual({ match: 'all', conditions: [{ field: 'tag', operator: 'in', values: ['t1', 't2'] }] })
    expect(hasTopLevelValue(two, 'tag', 't2')).toBe(true)
    const back = toggleTopLevelValue(two, 'tag', 't2')
    expect(back).toEqual(one)
    expect(toggleTopLevelValue(back, 'tag', 't1')).toBeNull()
  })

  it('adds another field as another "and" condition', () => {
    const f = toggleTopLevelValue(toggleTopLevelValue(null, 'tag', 't1'), 'country', 'c1')
    expect(f?.conditions).toEqual([
      { field: 'tag', operator: 'in', values: ['t1'] },
      { field: 'country', operator: 'in', values: ['c1'] },
    ])
  })

  it('wraps an "any" filter without groups in a group, so the new condition narrows', () => {
    const any: SearchFilter = { match: 'any', conditions: [{ field: 'tag', operator: 'in', values: ['t1'] }, { field: 'country', operator: 'in', values: ['c1'] }] }
    expect(toggleTopLevelValue(any, 'responsible', 'u1')).toEqual({
      match: 'all',
      conditions: [{ group: any }, { field: 'responsible', operator: 'in', values: ['u1'] }],
    })
  })

  it('refuses an "any" filter that already has a group (the tree is one level deep)', () => {
    const nested: SearchFilter = { match: 'any', conditions: [{ group: { match: 'all', conditions: [{ field: 'tag', operator: 'in', values: ['t1'] }] } }] }
    expect(canToggleTopLevelValue(nested, 'country', 'c1')).toBe(false)
    expect(toggleTopLevelValue(nested, 'country', 'c1')).toBe(nested)
  })

  it('refuses past 20 field conditions or 50 values', () => {
    const full: SearchFilter = { match: 'all', conditions: Array.from({ length: 20 }, (_, i) => ({ field: 'tag', operator: 'notIn', values: [`t${i}`] })) }
    expect(countFieldConditions(full)).toBe(20)
    expect(canToggleTopLevelValue(full, 'country', 'c1')).toBe(false)
    const wide: SearchFilter = { match: 'all', conditions: [{ field: 'tag', operator: 'in', values: Array.from({ length: 50 }, (_, i) => `t${i}`) }] }
    expect(canToggleTopLevelValue(wide, 'tag', 'x')).toBe(false)
    expect(canToggleTopLevelValue(wide, 'tag', 't3')).toBe(true)
  })
})
