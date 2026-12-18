import { describe, expect, it } from 'vitest'
import { addressErrors, type AddressParts } from '../constants/partner-form'

/**
 * The address is optional and partial. Line 1 and the country are the anchor; the city is not, and the rule is
 * one-directional — a city still requires its country, the reverse is fine. This is a decision about what gets
 * SENT, which is why it lives beside the payload builders rather than inside the component.
 */
const empty: AddressParts = {
  addressLine1: '',
  addressLine2: '',
  addressCityId: null,
  addressState: '',
  addressPostalCode: '',
  addressCountry: null,
}

describe('addressErrors', () => {
  it('accepts no address at all', () => {
    expect(addressErrors(empty)).toEqual({})
  })

  it('accepts the anchor without a city', () => {
    expect(addressErrors({ ...empty, addressLine1: '1 George St', addressCountry: 'country-1' })).toEqual({})
  })

  it('accepts the full address', () => {
    expect(
      addressErrors({
        addressLine1: '1 George St',
        addressLine2: 'Level 2',
        addressCityId: 'city-1',
        addressState: 'NSW',
        addressPostalCode: '2000',
        addressCountry: 'country-1',
      }),
    ).toEqual({})
  })

  it('requires line 1 when only a city is supplied', () => {
    expect(addressErrors({ ...empty, addressCityId: 'city-1', addressCountry: 'country-1' })).toEqual({
      addressLine1: 'Address line 1 is required when an address is supplied',
    })
  })

  it('requires the country when only line 1 is supplied', () => {
    expect(addressErrors({ ...empty, addressLine1: '1 George St' })).toEqual({
      addressCountry: 'Country is required when an address is supplied',
    })
  })

  it('requires both anchors when only a postal code is supplied', () => {
    // The orphan parts are never dropped in silence — which is the whole reason the trigger is any of the six
    // fields rather than line 1 alone.
    expect(addressErrors({ ...empty, addressPostalCode: '2000' })).toEqual({
      addressLine1: 'Address line 1 is required when an address is supplied',
      addressCountry: 'Country is required when an address is supplied',
    })
  })
})
