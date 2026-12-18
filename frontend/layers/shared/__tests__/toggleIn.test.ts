import { describe, expect, it } from 'vitest'
import { toggleIn } from '~~/layers/shared/utils/toggleIn'

// What PrimeVue's array-mode Checkbox (`v-model="arr" :value="v"`) did for a
// boolean UCheckbox: the list with `v` added or removed, as a new array.
describe('toggleIn', () => {
  it('adds a value that was not there', () => {
    expect(toggleIn(['a'], 'b', true)).toEqual(['a', 'b'])
  })

  it('does not duplicate a value already there', () => {
    expect(toggleIn(['a'], 'a', true)).toEqual(['a'])
  })

  it('removes a value on untick, and treats indeterminate as untick', () => {
    expect(toggleIn(['a', 'b'], 'a', false)).toEqual(['b'])
    expect(toggleIn(['a', 'b'], 'b', 'indeterminate')).toEqual(['a'])
  })

  it('never mutates the list it was given', () => {
    const list = ['a']
    toggleIn(list, 'b', true)
    expect(list).toEqual(['a'])
  })
})
