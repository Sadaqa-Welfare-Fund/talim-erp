import { describe, expect, it } from 'vitest'
import { readsAs, valueLabel } from '../utils/filter-sentence'
import type { SearchFilter } from '../types/search'
import { FIELDS } from './fixtures/search-fields'

const LABELS = { t1: 'WASH', c1: 'Kenya', p1: 'Clean Water Initiative' }

describe('readsAs', () => {
  it('reads the canvas example', () => {
    const filter: SearchFilter = {
      match: 'all',
      conditions: [
        { field: 'status', operator: 'in', values: ['Active', 'Draft'] },
        { field: 'tag', operator: 'in', values: ['t1'] },
        { group: { match: 'any', conditions: [
          { field: 'country', operator: 'in', values: ['c1'] },
          { field: 'responsible', operator: 'in', values: ['me'] },
        ] } },
      ],
    }
    expect(readsAs(filter, FIELDS, LABELS, ['Partners', 'Projects'])).toBe(
      'Type is Partners or Projects and status is Active or Draft and tag includes WASH and ( country is Kenya or responsible is me )',
    )
  })

  it('reads every operator', () => {
    const filter: SearchFilter = {
      match: 'any',
      conditions: [
        { field: 'tag', operator: 'all', values: ['t1', 't2'] },
        { field: 'tag', operator: 'notIn', values: ['t1'] },
        { field: 'responsible', operator: 'isEmpty', values: [] },
        { field: 'responsible', operator: 'isNotEmpty', values: [] },
        { field: 'overdue', operator: 'is', values: [true] },
        { field: 'due', operator: 'between', values: ['2026-01-01', '2026-01-31'] },
        { field: 'updated', operator: 'before', values: ['2026-02-01'] },
        { field: 'partner', operator: 'notIn', values: ['p1'] },
      ],
    }
    expect(readsAs(filter, FIELDS, LABELS)).toBe(
      'Tag includes all of WASH and t2 or tag excludes WASH or responsible is empty or responsible is set'
      + ' or overdue is yes or due date is between 01/01/2026 and 31/01/2026 or updated is before 01/02/2026'
      + ' or partner is not Clean Water Initiative',
    )
  })

  it('is empty without a filter or types', () => {
    expect(readsAs(null, FIELDS, {})).toBe('')
  })
})

describe('valueLabel', () => {
  it('names statuses, qualified ones with their type, enums, booleans and me', () => {
    expect(valueLabel('status', 'Active', FIELDS, {})).toBe('Active')
    expect(valueLabel('status', 'Projects:InProgress', FIELDS, {})).toBe('In Progress (Projects)')
    expect(valueLabel('priority', 'High', FIELDS, {})).toBe('High')
    expect(valueLabel('overdue', false, FIELDS, {})).toBe('no')
    expect(valueLabel('responsible', 'me', FIELDS, {})).toBe('me')
    expect(valueLabel('tag', 'zz', FIELDS, {})).toBe('zz')
  })
})
