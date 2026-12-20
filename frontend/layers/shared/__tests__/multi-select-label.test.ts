import { describe, expect, it } from 'vitest'
import {
  isCollapsedToCount,
  multiSelectLabel,
  selectedLabels,
} from '~~/layers/shared/utils/multi-select-label'

const items = [
  { id: 'ke', name: 'Kenya' },
  { id: 'ug', name: 'Uganda' },
  { id: 'tz', name: 'Tanzania' },
]

describe('multiSelectLabel', () => {
  it('is empty when nothing is chosen, so the placeholder shows', () => {
    expect(multiSelectLabel([], items, { maxLabels: 2 })).toBe('')
    expect(multiSelectLabel(null, items)).toBe('')
    expect(multiSelectLabel(undefined, items)).toBe('')
  })

  it('joins the chosen labels in choice order up to maxLabels', () => {
    expect(multiSelectLabel(['ug', 'ke'], items, { maxLabels: 2 })).toBe('Uganda, Kenya')
  })

  it('collapses to PrimeVue\'s default count past maxLabels', () => {
    expect(multiSelectLabel(['ke', 'ug', 'tz'], items, { maxLabels: 2 })).toBe('3 items selected')
  })

  it('uses a custom count label', () => {
    expect(multiSelectLabel(['ke', 'ug', 'tz'], items, { maxLabels: 2, countLabel: '{0} modules' })).toBe('3 modules')
  })

  it('never collapses without maxLabels', () => {
    expect(multiSelectLabel(['ke', 'ug', 'tz'], items)).toBe('Kenya, Uganda, Tanzania')
  })

  it('honours other value and label keys', () => {
    const opts = [{ value: 'Campaign', label: 'Campaigns' }]
    expect(multiSelectLabel(['Campaign'], opts, { valueKey: 'value', labelKey: 'label' })).toBe('Campaigns')
  })
})

describe('selectedLabels', () => {
  it('shows an id missing from the items as the bare id', () => {
    expect(selectedLabels(['ke', 'gone'], items)).toEqual(['Kenya', 'gone'])
  })
})

describe('isCollapsedToCount', () => {
  it('is true only past maxLabels', () => {
    expect(isCollapsedToCount(['a', 'b'], 2)).toBe(false)
    expect(isCollapsedToCount(['a', 'b', 'c'], 2)).toBe(true)
    expect(isCollapsedToCount(['a', 'b', 'c'])).toBe(false)
  })
})
