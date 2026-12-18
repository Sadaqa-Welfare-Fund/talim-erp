/**
 * Tags on the partner form go through `CatalogueSelect`, the same field the task create modal uses, so a catalogue
 * manager can add a missing tag in place and a retired tag the partner already carries stays selectable.
 *
 * Read from source, as `taskCreateModalTags.test.ts` does: mounting `PartnerForm` boots the whole three-group form
 * for one binding. The field's behaviour is covered by `CatalogueSelect.test.ts`; what reaches the wire is covered by
 * `partner-form-payload.test.ts`.
 *
 * That a retired tag the record holds still shows by name is mounted for real in `PartnerFormRetiredTag.test.ts`.
 */
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

const src = readFileSync(join(__dirname, '..', 'components', 'PartnerForm.vue'), 'utf8')

describe('PartnerForm tags', () => {
  const field = () =>
    (src.match(/<CatalogueSelect\b[\s\S]*?\/?>/g) ?? []).find(t => t.includes('catalogue="tag"')) ?? ''

  it('binds the tags through CatalogueSelect as a multiple tag field', () => {
    expect(field()).toMatch(/\bmultiple\b/)
    expect(field()).toMatch(/v-model="form\.tags"/)
  })

  it('loads the tag catalogue for the field to read', () => {
    expect(src).toMatch(/ensureLoaded\(\[[^\]]*'tag'[^\]]*\]\)/)
  })

  it('seeds an empty tag list on create', () => {
    expect(src).toMatch(/reactive<FormState>\(\{[\s\S]*?\btags: \[\][\s\S]*?\}\)/)
  })
})
