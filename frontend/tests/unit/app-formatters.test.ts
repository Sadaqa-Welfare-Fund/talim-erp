import { describe, expect, it } from 'vitest'
import { useAppFormatters } from '~~/layers/shared/composables/useAppFormatters'

describe('useAppFormatters', () => {
  const { formatDate, initials, humanize, formatCurrency } = useAppFormatters()

  it('formats an ISO date as DD/MM/YYYY (en-AU)', () => {
    expect(formatDate('2026-03-09T12:00:00.000Z')).toBe('09/03/2026')
  })

  it('returns an em-dash for nullish dates', () => {
    expect(formatDate(null)).toBe('—')
    expect(formatDate(undefined)).toBe('—')
  })

  it('returns an em-dash for invalid dates', () => {
    expect(formatDate('not-a-date')).toBe('—')
  })

  it('builds two-letter uppercase initials', () => {
    expect(initials('Jane Doe')).toBe('JD')
    expect(initials('')).toBe('?')
  })

  it('humanizes PascalCase', () => {
    expect(humanize('PartnerCreated')).toBe('Partner Created')
  })

  it('defaults currency to AUD', () => {
    expect(formatCurrency(1234.5)).toBe('$1,234.50')
  })

  it('formats a date-time as DD/MM/YYYY HH:mm, 24-hour', () => {
    const { formatDateTime } = useAppFormatters()
    expect(formatDateTime(new Date(2026, 2, 9, 14, 5))).toBe('09/03/2026 14:05')
  })

  it('formats currency for TRY, USD and AUD with en-AU grouping', () => {
    for (const c of ['TRY', 'USD', 'AUD'] as const) {
      expect(formatCurrency(1234.5, c)).toMatch(/1[,.\s]?234/)
    }
  })
})
