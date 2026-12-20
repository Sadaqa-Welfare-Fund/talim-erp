import { describe, expect, it } from 'vitest'
import { useAppFormatters } from '~~/layers/shared/composables/useAppFormatters'

const { formatBytes } = useAppFormatters()

describe('formatBytes', () => {
  it('leaves bytes whole', () => {
    // No decimal below KB — "512.0 B" is noise.
    expect(formatBytes(0)).toBe('0 B')
    expect(formatBytes(1)).toBe('1 B')
    expect(formatBytes(512)).toBe('512 B')
    expect(formatBytes(1023)).toBe('1023 B')
  })

  it('switches to KB at exactly 1024', () => {
    expect(formatBytes(1024)).toBe('1 KB')
    expect(formatBytes(1536)).toBe('1.5 KB')
  })

  it('drops a trailing zero rather than printing 2.0 MB', () => {
    expect(formatBytes(2 * 1024 * 1024)).toBe('2 MB')
  })

  it('renders the API ceiling as exactly 10 MB', () => {
    // BINARY units matter here. In decimal units this same value reads as
    // 10.5 MB and would look like it is over a limit it exactly meets.
    expect(formatBytes(10 * 1024 * 1024)).toBe('10 MB')
  })

  it('rounds to one decimal above KB', () => {
    expect(formatBytes(1_258_291)).toBe('1.2 MB')
    expect(formatBytes(348_160)).toBe('340 KB')
  })

  it('stops climbing at TB rather than running off the unit table', () => {
    expect(formatBytes(1024 ** 4)).toBe('1 TB')
    expect(formatBytes(1024 ** 5)).toBe('1024 TB')
  })

  it('renders a dash for absent or nonsense sizes', () => {
    // A size column should not print "NaN B" if the field ever arrives null.
    expect(formatBytes(null)).toBe('—')
    expect(formatBytes(undefined)).toBe('—')
    expect(formatBytes(-1)).toBe('—')
    expect(formatBytes(Number.NaN)).toBe('—')
  })
})
