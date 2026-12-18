import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'
import { entity, entityIcon } from '~~/layers/shared/theme/tokens'

/**
 * A detail page's identity card prints its meta icons (dates, owner, contact
 * channels, created) in the module's colour — the same hue as the identity
 * tile — so the card reads as that module's and not as grey scaffolding.
 */
const root = join(__dirname, '..', '..')
// The contact's identity card became a profile rail; its icon colour is pinned in ContactProfile.test.ts.
// The campaign's did too, and its rail prints no meta icons: its facts are labelled, not iconed.
// So did the project's (ProjectIdentity + ProjectProfile), for the same reason.
// The partner's became a rail too; its reach block keeps the meta icons.
const HEADERS = ['partners/components/PartnerReach']

describe('detail header meta icons', () => {
  it('entityIcon is the text colour of each entity chip, light and dark', () => {
    for (const [key, chip] of Object.entries(entity)) {
      const text = chip.split(' ').filter(c => /^(dark:)?text-/.test(c)).join(' ')
      expect(entityIcon[key as keyof typeof entityIcon], key).toBe(text)
    }
  })

  it.each(HEADERS)('%s colours every meta icon with the module colour', (file) => {
    const src = readFileSync(join(root, 'layers', `${file}.vue`), 'utf8')
    const meta = src.match(/<UIcon name="i-[a-z]+-[a-z-]+" class="text-2xs"[^>]*\/>/g) ?? []
    expect(meta.length).toBeGreaterThan(0)
    for (const icon of meta) expect(icon).toContain(':class="metaIconClass"')
  })
})
