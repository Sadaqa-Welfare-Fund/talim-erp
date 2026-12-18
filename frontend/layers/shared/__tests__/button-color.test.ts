import { describe, expect, it } from 'vitest'
import { toButtonColor } from '~~/layers/shared/utils/button-color'

describe('toButtonColor', () => {
  it('maps secondary to neutral', () => {
    expect(toButtonColor('secondary')).toBe('neutral')
  })

  it('maps danger and error to error', () => {
    expect(toButtonColor('danger')).toBe('error')
    expect(toButtonColor('error')).toBe('error')
  })

  it('maps warn to warning', () => {
    expect(toButtonColor('warn')).toBe('warning')
  })

  it('maps success to success', () => {
    expect(toButtonColor('success')).toBe('success')
  })

  it('maps info to info', () => {
    expect(toButtonColor('info')).toBe('info')
  })

  it('falls back to primary for undefined or unknown severities', () => {
    expect(toButtonColor(undefined)).toBe('primary')
    expect(toButtonColor('something-else')).toBe('primary')
  })
})
