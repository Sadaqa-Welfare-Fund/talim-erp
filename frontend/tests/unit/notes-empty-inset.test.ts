import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

/**
 * The /notes and /interactions pages are lists, not a table, so its empty and failed statements
 * don't sit in a table's empty cell. They take that cell's inset (12px 16px)
 * themselves, so they read as the list pages' statements do — inside the card,
 * not flush against its edges.
 */
const read = (p: string) => readFileSync(join(__dirname, '..', '..', p), 'utf8')

describe('list-page empty and failed statements', () => {
  it.each(['layers/notes/pages/notes/index.vue', 'layers/interactions/pages/interactions/index.vue'])('%s insets each statement like a table empty cell', (file) => {
    const src = read(file)
    const tags = src.match(/<(AppEmptyState|AppFailedState)\b[\s\S]*?\/>/g) ?? []
    expect(tags.length).toBe(3)
    for (const tag of tags) expect(tag).toMatch(/class="mx-4 my-3"/)
  })
})
