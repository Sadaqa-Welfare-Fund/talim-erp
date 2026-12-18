import { describe, expect, it } from 'vitest'
import { toneIcon, entityIcon } from '~~/layers/shared/theme/tokens'

/**
 * A stat card's icon speaks the same colour as the AppStatusChip mark for the
 * same tone, so a card and a table row never disagree about a status.
 */
describe('toneIcon', () => {
  it('names every AppStatusChip tone', () => {
    expect(Object.keys(toneIcon).sort()).toEqual(['danger', 'info', 'neutral', 'primary', 'success', 'warn'])
  })

  it('gives every tone a light and a dark text colour, and no background', () => {
    for (const cls of Object.values(toneIcon)) {
      expect(cls).not.toMatch(/(^|[\s:])bg-/)
      expect(cls).toMatch(/dark:text-|ledger-ink-/)
    }
  })

  it('reuses the colour families of the status marks', () => {
    expect(toneIcon.neutral).toContain('text-surface-500')
    expect(toneIcon.primary).toContain('text-primary-600')
    expect(toneIcon.success).toContain('text-primary-600')
    expect(toneIcon.info).toContain('text-sky-600')
    expect(toneIcon.danger).toBe('ledger-ink-alert')
    expect(toneIcon.warn).toBe('ledger-ink-flash')
  })

  it('leaves the module colours to entityIcon', () => {
    expect(entityIcon.campaign).toContain('fuchsia')
  })
})
