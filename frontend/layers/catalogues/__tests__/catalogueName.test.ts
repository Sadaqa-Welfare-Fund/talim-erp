import { describe, expect, it } from 'vitest'

import { canonical, nameKey } from '~~/layers/catalogues/utils/catalogue-name'

describe('canonical', () => {
  it('trims the ends', () => {
    expect(canonical('  Education  ')).toBe('Education')
  })

  it('collapses inner whitespace runs to one space', () => {
    expect(canonical('Foo   Bar\tBaz')).toBe('Foo Bar Baz')
  })

  it('treats a pasted NBSP as whitespace', () => {
    expect(canonical('Foo  Bar')).toBe('Foo Bar')
  })

  it('keeps the casing', () => {
    expect(canonical('eDucation')).toBe('eDucation')
  })
})

describe('nameKey', () => {
  it('matches names that differ only in case and spacing', () => {
    expect(nameKey('  Foo  BAR ')).toBe(nameKey('foo bar'))
  })

  it('tells different names apart', () => {
    expect(nameKey('Foo')).not.toBe(nameKey('Food'))
  })
})
