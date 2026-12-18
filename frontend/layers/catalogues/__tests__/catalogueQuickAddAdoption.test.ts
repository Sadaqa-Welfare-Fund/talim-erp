/**
 * Change 6 of the inline catalogue create (2026-12-01): every create/edit form field that picks a CODE-CARRYING
 * catalogue (campaign type, country, currency) sits inside a `CatalogueQuickAdd`, with a `CatalogueQuickAddEmpty` in
 * its menu's `#empty` slot, and takes the row the dialog created.
 *
 * Read from source, as `catalogueSelectAdoption.test.ts` does. The behaviour is `CatalogueQuickAdd.test.ts`.
 * List filters never create, so they are not here.
 */
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

const root = join(__dirname, '..', '..')
const read = (p: string) => readFileSync(join(root, p), 'utf8')

/** Each `<CatalogueQuickAdd catalogue="…">…</CatalogueQuickAdd>` block for one catalogue. */
function blocks(src: string, catalogue: string): string[] {
  return (src.match(/<CatalogueQuickAdd\b[\s\S]*?<\/CatalogueQuickAdd>/g) ?? [])
    .filter(b => b.includes(`catalogue="${catalogue}"`))
}

interface Case {
  file: string
  catalogue: string
  items: string
  /** What `@created` must assign the created row to. */
  assigns: string
}

const cases: Case[] = [
  { file: 'campaigns/components/CampaignForm.vue', catalogue: 'campaignType', items: 'campaignTypeOptions', assigns: 'form.campaignTypeId = rows[0]!.id' },
  { file: 'projects/components/ProjectCreateModal.vue', catalogue: 'country', items: `cat.options('country')`, assigns: 'form.country = rows[0]!.id' },
  { file: 'projects/components/ProjectCreateModal.vue', catalogue: 'currency', items: `cat.options('currency')`, assigns: 'form.currency = rows[0]!.id' },
  { file: 'projects/components/ProjectForm.vue', catalogue: 'country', items: 'countryOptions', assigns: 'form.country = rows[0]!.id' },
  { file: 'projects/components/ProjectForm.vue', catalogue: 'currency', items: 'currencyOptions', assigns: 'form.currency = rows[0]!.id' },
  { file: 'contacts/components/ContactForm.vue', catalogue: 'country', items: 'countryOptions', assigns: 'form.country = rows[0]!.id' },
  { file: 'partners/components/PartnerForm.vue', catalogue: 'country', items: 'addressCountryOptions', assigns: 'form.addressCountry = rows[0]!.id' },
  { file: 'partners/components/PartnerForm.vue', catalogue: 'country', items: 'countryOptions', assigns: 'form.countries = [...form.countries, ...rows.map(r => r.id)]' },
  // Bound by CODE: the bank account persists the currency's code, not its id.
  { file: 'partners/components/form/PartnerBankAccountDialog.vue', catalogue: 'currency', items: `cat.options('currency')`, assigns: "form.currency = rows[0]!.code ?? ''" },
]

describe('code-carrying catalogue form fields offer the quick add', () => {
  it.each(cases)('$file wraps $items in a CatalogueQuickAdd', ({ file, catalogue, items, assigns }) => {
    const found = blocks(read(file), catalogue).filter(b => b.includes(`:items="${items}"`))

    expect(found).toHaveLength(1)
    const block = found[0]!
    expect(block).toMatch(/<template #empty="\{ searchTerm \}">\s*<CatalogueQuickAddEmpty :search="searchTerm" \/>/)
    expect(block).toContain(assigns)
  })
})
