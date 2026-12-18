import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'
import { describe, expect, it } from 'vitest'

/**
 * Nuxt UI's select menus already draw an item's `icon` as its leading icon. A
 * `#item-label` slot that renders `item.icon` again puts two icons on every
 * option (the "Attach to" type pickers and owner filters did exactly that).
 */
const root = join(__dirname, '..', '..')

function vueFiles(dir: string): string[] {
  return readdirSync(dir).flatMap((e) => {
    const p = join(dir, e)
    if (statSync(p).isDirectory()) return e === 'node_modules' ? [] : vueFiles(p)
    return e.endsWith('.vue') ? [p] : []
  })
}

describe('select item icons', () => {
  it('no item slot re-renders the icon the menu already draws', () => {
    const offenders = ['app', 'layers'].flatMap(d => vueFiles(join(root, d)))
      .filter(f => /<template #item(-label|-leading)?="[^"]*">[\s\S]{0,200}?<UIcon :name="item\.icon"/.test(readFileSync(f, 'utf8')))
      .map(f => relative(root, f))
    expect(offenders).toEqual([])
  })
  it('draws option icons at 16px, the size of talim\'s 13px option text', async () => {
    // Nuxt UI composes `size` after `slots`, and its md size gives option icons
    // `size-5` (20px), too heavy beside 13px labels; the size variant must say so.
    const { default: config } = await import('../../app/app.config')
    const ui = (config as { ui: Record<string, { variants?: { size?: Record<string, { itemLeadingIcon?: string }> } }> }).ui
    for (const name of ['select', 'selectMenu', 'inputMenu']) {
      for (const size of ['sm', 'md']) {
        expect(ui[name]?.variants?.size?.[size]?.itemLeadingIcon, `${name}.${size}`).toMatch(/\bsize-4\b/)
      }
    }
  })
})
