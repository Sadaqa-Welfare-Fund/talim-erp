/**
 * Tags on the task create modal go through `CatalogueSelect`, the field that lets a catalogue manager create a
 * missing tag without leaving the modal — the first consumer of the inline catalogue create (2026-11-30).
 *
 * Read from source, as `catalogueCodeSearch.test.ts` does: mounting the modal would boot `UModal` and the whole task
 * form for one binding. The field's behaviour is covered by `CatalogueSelect.test.ts`.
 */
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

const src = readFileSync(join(__dirname, '..', 'components', 'TaskCreateModal.vue'), 'utf8')

describe('TaskCreateModal tags', () => {
  it('binds the tags through CatalogueSelect as a multiple tag field', () => {
    const tag = (src.match(/<CatalogueSelect\b[\s\S]*?\/?>/g) ?? []).find(t => t.includes('catalogue="tag"')) ?? ''

    expect(tag).toMatch(/catalogue="tag"/)
    expect(tag).toMatch(/\bmultiple\b/)
    expect(tag).toMatch(/v-model="form\.tagIds"/)
  })

  it('no longer offers tags through a plain USelectMenu', () => {
    expect(src).not.toMatch(/:items="cat\.options\('tag'\)"/)
  })

  it('still loads the tag catalogue for the field to read', () => {
    expect(src).toMatch(/ensureLoaded\(\[[^\]]*'tag'[^\]]*\]\)/)
  })
})
