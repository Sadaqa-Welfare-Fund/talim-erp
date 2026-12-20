import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

/**
 * A row that needs attention (a team member with no role) is flagged on the
 * row's own leading edge: a 3px inset rule in the Ledger warning ink, the full
 * height of the row, square, taking no layout space — not a floating bar inside
 * one cell.
 */
const root = join(__dirname, '..', '..')
const read = (p: string) => readFileSync(join(root, p), 'utf8')

describe('row flag', () => {
  it('main.css draws the flag on the row\'s first cell in the warning ink', () => {
    expect(read('app/assets/css/main.css'))
      .toMatch(/tr\.app-row-flag > td:first-child\s*\{[^}]*box-shadow:\s*inset 3px 0 0 var\(--ledger-flash\)/)
  })

  it('team management flags role-less people through rowClass, not a floating bar', () => {
    const src = read('layers/identity/pages/team-management/index.vue')
    expect(src).toMatch(/:row-class="[^"]*"/)
    expect(src).toMatch(/app-row-flag/)
    expect(src).not.toMatch(/absolute -left-4[^"]*w-\[3px\]/)
    expect(src).not.toMatch(/\b(bg|text)-amber-\d{3}\b/)
  })
})
