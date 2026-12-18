// @vitest-environment nuxt
/**
 * The module filter as a row of chips: one tap per module, the module's colour
 * on each, and "All" for no narrowing. Notes and Documents are not offered —
 * they keep no activity log, so picking them always returned an empty feed.
 */
import { describe, expect, it } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

import InteractionModuleChips from '~~/layers/interactions/components/InteractionModuleChips.vue'
import type { InteractionEntityType } from '~~/layers/interactions/types/interaction'

async function mountChips(modelValue: InteractionEntityType[] = []) {
  return mountSuspended(InteractionModuleChips, {
    props: {
      modelValue,
      'onUpdate:modelValue': () => {},
    },
  })
}

const chips = (w: Awaited<ReturnType<typeof mountChips>>) => w.findAll('button')

describe('InteractionModuleChips', () => {
  it('offers All and the five modules that keep a log', async () => {
    const w = await mountChips()

    expect(chips(w).map((b) => b.text())).toEqual(['All', 'Partners', 'Contacts', 'Campaigns', 'Projects', 'Tasks'])
  })

  it('presses All when no module is picked', async () => {
    const w = await mountChips()

    expect(chips(w)[0]!.attributes('aria-pressed')).toBe('true')
    expect(chips(w)[1]!.attributes('aria-pressed')).toBe('false')
  })

  it('presses the picked modules and releases All', async () => {
    const w = await mountChips(['Projects'])

    expect(chips(w)[0]!.attributes('aria-pressed')).toBe('false')
    expect(chips(w)[4]!.attributes('aria-pressed')).toBe('true')
  })

  it('adds a module on tap and reports the change', async () => {
    const w = await mountChips(['Projects'])

    await chips(w)[1]!.trigger('click')

    expect(w.emitted('update:modelValue')!.at(-1)).toEqual([['Projects', 'Partners']])
    expect(w.emitted('change')).toHaveLength(1)
  })

  it('removes a picked module on a second tap', async () => {
    const w = await mountChips(['Projects', 'Tasks'])

    await chips(w)[4]!.trigger('click')

    expect(w.emitted('update:modelValue')!.at(-1)).toEqual([['Tasks']])
  })

  it('clears every module when All is tapped', async () => {
    const w = await mountChips(['Projects', 'Tasks'])

    await chips(w)[0]!.trigger('click')

    expect(w.emitted('update:modelValue')!.at(-1)).toEqual([[]])
    expect(w.emitted('change')).toHaveLength(1)
  })

  it('does nothing when All is tapped with nothing picked', async () => {
    const w = await mountChips()

    await chips(w)[0]!.trigger('click')

    expect(w.emitted('change')).toBeUndefined()
  })
})
