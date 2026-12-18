/**
 * Country and currency pickers carry ~195 / ~153 options. People reach for the
 * code ("USD", "AED", "YEM") as often as the name, and USelectMenu searches only
 * the label by default — so every country and currency select must also search
 * the `code` field the catalogue directory already returns.
 */
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

const root = join(__dirname, '..', '..', '..')
const read = (p: string) => readFileSync(join(root, p), 'utf8')

/** Opening `<USelectMenu …>` tags whose items are a country or currency list. */
function codeCatalogueSelects(src: string): string[] {
  const tags = src.match(/<USelectMenu\b[\s\S]*?>/g) ?? []
  return tags.filter(tag =>
    /:items="(cat\.options\('(country|currency)'\)|\w*(country|currency)Options)"/i.test(tag))
}

describe('country and currency selects search by code', () => {
  it.each([
    ['layers/projects/components/ProjectCreateModal.vue', 2],
    ['layers/projects/components/ProjectForm.vue', 2],
    ['layers/projects/components/ProjectFilters.vue', 1],
    ['layers/contacts/components/ContactForm.vue', 1],
    ['layers/contacts/components/ContactFilters.vue', 1],
    ['layers/partners/components/PartnerForm.vue', 2],
    ['layers/partners/components/PartnerFilters.vue', 1],
    ['layers/partners/components/form/PartnerBankAccountDialog.vue', 1],
  ])('%s searches name and code in every country/currency select', (file, expected) => {
    const selects = codeCatalogueSelects(read(file))

    expect(selects).toHaveLength(expected)
    for (const tag of selects) {
      expect(tag).toMatch(/:filter-fields="\['name', 'code'\]"/)
    }
  })
})
