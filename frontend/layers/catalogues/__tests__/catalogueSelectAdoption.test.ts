/**
 * Change 2 of the inline catalogue create (2026-11-30): every create/edit form field that picks a NAME-ONLY catalogue
 * goes through `CatalogueSelect`, so a catalogue manager can create a missing row without leaving the form.
 *
 * Read from source, as `taskCreateModalTags.test.ts` does: mounting each form would boot `UModal` and the whole form
 * for one binding. The field's behaviour is covered by `CatalogueSelect.test.ts`.
 *
 * Out of scope here: programArea (change 3), city (change 4), the code-bearing catalogues (country, currency,
 * campaignType — Settings only) and every list filter, which never creates.
 */
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

const root = join(__dirname, '..', '..')
const read = (p: string) => readFileSync(join(root, p), 'utf8')

/** Opening `<CatalogueSelect …>` tags for one catalogue in a source file. */
function fields(src: string, catalogue: string): string[] {
  return (src.match(/<CatalogueSelect\b[\s\S]*?\/?>/g) ?? [])
    .filter(tag => tag.includes(`catalogue="${catalogue}"`))
}

interface Case {
  file: string
  catalogue: string
  model: string
  multiple: boolean
  /** The `initial` binding an edit form passes so a since-retired value still shows by name. */
  initial?: string
}

const cases: Case[] = [
  { file: 'tasks/components/TaskCreateModal.vue', catalogue: 'taskType', model: 'form.taskType', multiple: false },
  { file: 'notes/components/NoteFollowUpFields.vue', catalogue: 'taskType', model: 'form.taskTypeId', multiple: false },
  { file: 'documents/components/DocumentUploadModal.vue', catalogue: 'documentType', model: 'form.documentTypeId', multiple: false },
  { file: 'documents/components/DocumentEditModal.vue', catalogue: 'documentType', model: 'form.documentTypeId', multiple: false, initial: 'props.document.documentType' },
  { file: 'projects/components/ProjectCreateModal.vue', catalogue: 'projectType', model: 'form.projectType', multiple: false },
  { file: 'projects/components/ProjectForm.vue', catalogue: 'projectType', model: 'form.projectType', multiple: false, initial: 'props.initial?.projectType' },
  { file: 'partners/components/PartnerForm.vue', catalogue: 'partnerType', model: 'form.partnerType', multiple: false, initial: 'props.initial?.partnerType' },
  { file: 'partners/components/PartnerForm.vue', catalogue: 'redFlag', model: 'form.redFlags', multiple: true, initial: 'props.initial?.redFlags' },
  { file: 'partners/components/PartnerComplianceModal.vue', catalogue: 'redFlag', model: 'form.redFlags', multiple: true, initial: 'props.partner.redFlags' },
  { file: 'contacts/components/ContactForm.vue', catalogue: 'language', model: 'form.languages', multiple: true, initial: 'props.initial?.languages' },
]

describe('name-only catalogue form fields use CatalogueSelect', () => {
  it.each(cases)('$file binds $catalogue through CatalogueSelect', ({ file, catalogue, model, multiple, initial }) => {
    const found = fields(read(file), catalogue)

    expect(found).toHaveLength(1)
    const tag = found[0]!
    expect(tag).toContain(`v-model="${model}"`)
    if (multiple) expect(tag).toMatch(/\smultiple\b/)
    else expect(tag).not.toMatch(/\smultiple\b/)
    if (initial) expect(tag).toContain(`:initial="${initial}"`)
  })

  it.each(cases)('$file no longer offers $catalogue through a plain select', ({ file, catalogue }) => {
    const plain = (read(file).match(/<USelect(Menu)?\b[\s\S]*?>/g) ?? []).filter(tag =>
      new RegExp(`:items="(cat\\.options\\('${catalogue}'\\)|${catalogue}Options|${catalogue}s)"`).test(tag)
      || (catalogue === 'documentType' && tag.includes(':items="typeOptions"')))

    expect(plain).toEqual([])
  })
})

/**
 * Change 3: programArea. One partner surface holds up to four pickers on this catalogue (the partner's own claim and
 * the three judgement roles), and a row retired while held under ANY of them must survive in EACH — the user may be
 * moving it between roles. So every picker receives the same combined `initial`.
 */
const programAreaCases = [
  {
    file: 'partners/components/PartnerForm.vue',
    models: ['form.programAreas', 'form.recommendedFor', 'form.cautionFor', 'form.avoidFor'],
  },
  {
    file: 'partners/components/PartnerComplianceModal.vue',
    models: ['form.recommendedFor', 'form.cautionFor', 'form.avoidFor'],
  },
]

describe('programArea form fields use CatalogueSelect', () => {
  it.each(programAreaCases)('$file binds every programme-area picker through CatalogueSelect', ({ file, models }) => {
    const found = fields(read(file), 'programArea')

    expect(found.map(tag => tag.match(/v-model="([^"]+)"/)?.[1])).toEqual(models)
    for (const tag of found) {
      expect(tag).toMatch(/\smultiple\b/)
      expect(tag).toContain(':initial="heldProgramAreas"')
    }
  })

  it.each(programAreaCases)('$file no longer offers programme areas through a plain select', ({ file }) => {
    const plain = (read(file).match(/<USelect(Menu)?\b[\s\S]*?>/g) ?? [])
      .filter(tag => /:items="(cat\.options\('programArea'\)|programAreaOptions)"/.test(tag))

    expect(plain).toEqual([])
  })
})
