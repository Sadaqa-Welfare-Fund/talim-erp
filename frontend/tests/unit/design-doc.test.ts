import { existsSync, readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'

const path = resolve(__dirname, '../../DESIGN.md')

describe('DESIGN.md', () => {
  it('exists', () => {
    expect(existsSync(path)).toBe(true)
  })

  it('has the design-system sections', () => {
    const text = readFileSync(path, 'utf8')
    for (const heading of [
      '## Colors',
      '## Typography',
      '## Shapes',
      '## Components',
      '## Where talim diverges',
    ]) {
      expect(text).toContain(heading)
    }
  })

  it('records the single green ramp and that data-brand is never set', () => {
    const text = readFileSync(path, 'utf8')
    expect(text).toContain('data-brand')
    expect(text).toContain('green')
  })
})
