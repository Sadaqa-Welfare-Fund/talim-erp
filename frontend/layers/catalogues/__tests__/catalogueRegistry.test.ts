import { describe, expect, it } from 'vitest'
import { CATALOGUE_KEYS } from '~~/layers/shared/types/catalogue'
import {
  CURATED_CATALOGUES,
  CODE_CATALOGUES,
  CODE_PATTERN,
  curatedByKey,
} from '~~/layers/catalogues/constants/catalogue-registry'

describe('catalogue registry', () => {
  it('covers every key the endpoint serves, with no overlap', () => {
    // Twelve curated and eleven from code. It was eleven and eleven while
    // `city` was missing from BOTH the union and this registry — and that
    // omission is the one that mattered, because `cityId` had by then become
    // required on partner, contact and project writes. A count that merely
    // agrees with itself cannot catch that, which is why the union is asserted
    // against the registry below rather than against a number.
    expect(CURATED_CATALOGUES).toHaveLength(12)
    expect(CODE_CATALOGUES).toHaveLength(11)

    // A key in both groups would render twice in the rail and offer an edit for
    // something with no endpoint.
    const curated = new Set(CURATED_CATALOGUES.map((c) => c.key))
    for (const c of CODE_CATALOGUES) expect(curated.has(c.key)).toBe(false)
  })

  it('leaves no catalogue key unaccounted for', () => {
    // THE ASSERTION THE COUNTS CANNOT MAKE. Two numbers that agree with each
    // other prove nothing about the set they describe; this compares the
    // registry against the key union itself, which is why `CatalogueKey` is
    // derived from a runtime array rather than written as a bare union.
    //
    // While `city` was absent it was absent from BOTH sides, so every count
    // still added up and the field stayed unsendable.
    const known = new Set<string>([
      ...CURATED_CATALOGUES.map((c) => c.key),
      ...CODE_CATALOGUES.map((c) => c.key),
    ])

    for (const key of CATALOGUE_KEYS) expect(known.has(key), key).toBe(true)
    expect(known.size).toBe(CATALOGUE_KEYS.length)
  })

  it('curates the one parented catalogue, and only it', () => {
    const parented = CURATED_CATALOGUES.filter((c) => c.parent)

    // `city` is the only catalogue whose rows hang off another's. If a second
    // one appears, the admin screen's single parent chooser needs revisiting
    // rather than copying.
    expect(parented.map((c) => c.key)).toEqual(['city'])
    expect(parented[0]!.parent).toEqual({ key: 'country', label: 'Country' })
  })

  it('gives every curated catalogue BOTH spellings, and they differ', () => {
    for (const c of CURATED_CATALOGUES) {
      expect(c.key).toBeTruthy()
      expect(c.route).toBeTruthy()
      // The directory key is camel singular, the admin route kebab plural. If
      // these were ever equal, one of them is wrong.
      expect(c.route).not.toBe(c.key)
    }
  })

  it('spells the routes the server expects, not a derivation of the key', () => {
    // The four that break a camel-to-kebab-plus-`s` rule. A derivation would
    // produce `redFlags`, `programAreas`, `countrys` and `currencys` — routes
    // that 404 under names that look right.
    expect(curatedByKey('redFlag')?.route).toBe('red-flags')
    expect(curatedByKey('programArea')?.route).toBe('program-areas')
    expect(curatedByKey('country')?.route).toBe('countries')
    expect(curatedByKey('currency')?.route).toBe('currencies')
  })

  it('marks currencies as the one catalogue with a non-unique name', () => {
    // Two currencies may both be called "Dollar" with different codes. A
    // client-side duplicate check there would refuse what the server accepts.
    expect(curatedByKey('currency')?.nameIsUnique).toBe(false)
    for (const c of CURATED_CATALOGUES.filter((x) => x.key !== 'currency')) {
      expect(c.nameIsUnique).toBe(true)
    }
  })

  it('carries each catalogue\'s own name limit rather than one shared number', () => {
    // The limits genuinely differ; a single constant would be wrong for most.
    expect(curatedByKey('partnerType')?.nameMax).toBe(120)
    expect(curatedByKey('projectType')?.nameMax).toBe(200)
    expect(curatedByKey('currency')?.nameMax).toBe(100)
  })

  it('gives a description limit exactly to the shape that has one', () => {
    for (const c of CURATED_CATALOGUES) {
      if (c.shape === 'name+description') expect(c.descriptionMax).toBe(1000)
      else expect(c.descriptionMax).toBeUndefined()
    }
  })

  /**
   * The usage line is the only thing on the screen that says what an edit will
   * reach, so an empty one leaves an administrator guessing and an overlong one
   * pushes the table off the fold. Both are cheap to prevent and invisible until
   * someone adds the twelfth catalogue.
   */
  it('tells every catalogue, curated or not, where it is used', () => {
    for (const c of [...CURATED_CATALOGUES, ...CODE_CATALOGUES]) {
      expect(c.usage, c.key).toBeTruthy()
      expect(c.usage.startsWith('Used'), c.key).toBe(true)
      expect(c.usage.endsWith('.'), c.key).toBe(true)
      // Two lines on the narrowest pane the layout produces.
      expect(c.usage.length, c.key).toBeLessThanOrEqual(130)
    }
  })

  it('resolves a key to its group', () => {
    expect(curatedByKey('tag')).toBeDefined()
    expect(curatedByKey('taskStatus')).toBeUndefined()
  })
})

describe('CODE_PATTERN', () => {
  it('accepts exactly three letters', () => {
    expect(CODE_PATTERN.test('KEN')).toBe(true)
    expect(CODE_PATTERN.test('ken')).toBe(true)
  })

  it('refuses anything else', () => {
    // The server's rule is `^[A-Za-z]{3}$` — not "at least three", not "three
    // characters". Applied here so a short code never leaves the browser.
    expect(CODE_PATTERN.test('KE')).toBe(false)
    expect(CODE_PATTERN.test('KENY')).toBe(false)
    expect(CODE_PATTERN.test('K3N')).toBe(false)
    expect(CODE_PATTERN.test('K N')).toBe(false)
    expect(CODE_PATTERN.test('')).toBe(false)
  })
})
