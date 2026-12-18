/**
 * "The read did not come back" has one shape: AppFailedState, an alert
 * statement with a retry. These guard the places that printed it by hand, or
 * printed a failure in the empty/not-found shape.
 */
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

const root = join(__dirname, '..', '..', '..')
const read = (p: string) => readFileSync(join(root, p), 'utf8')

describe('failed states', () => {
  it.each([
    'layers/dashboard/pages/index.vue',
    'layers/notes/components/NotesPanel.vue',
  ])('%s prints its failure through AppFailedState, not a raw alert statement', (file) => {
    const src = read(file)
    expect(src).not.toMatch(/<LedgerStatement[^>]*tone="alert"/)
    expect(src).toMatch(/<AppFailedState[\s\S]*?@retry=/)
  })

  it('notifications never print the raw store error as the failure line', () => {
    expect(read('layers/notifications/pages/notifications/index.vue')).not.toMatch(/:subtitle="store\.error"/)
  })

  it.each([
    ['partners', 'partner'],
    ['campaigns', 'campaign'],
    ['contacts', 'contact'],
    ['projects', 'project'],
    // tasks: no detail page any more — `TaskPane` makes the same distinction,
    // tested in TaskPane.test.ts.
  ])('the %s detail page tells a failed read from a missing record', (mod, store) => {
    const src = read(`layers/${mod}/pages/${mod}/[id]/index.vue`)
    const failed = new RegExp(`<AppFailedState\\s+v-else-if="!${store}\\.current && ${store}\\.error && !${store}\\.notFound"[\\s\\S]*?@retry="${store}\\.fetchOne\\(id\\)"`)
    expect(src).toMatch(failed)
    // The not-found statement comes after the failure branch, so a 500 never reads as "not found".
    expect(src.indexOf('<AppFailedState')).toBeLessThan(src.indexOf('not found"'))
  })
})
