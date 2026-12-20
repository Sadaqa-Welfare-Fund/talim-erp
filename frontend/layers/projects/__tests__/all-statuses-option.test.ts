// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import { USelect } from '#components'
import { ALL_STATUSES_OPTION } from '~~/layers/projects/constants/project-status'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()`, which never settles in the
// nuxt environment (see UserMenu.test.ts). Nothing here is about auth; this
// only lets the select mount.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

/**
 * The Projects tab opens resting on "All statuses". That is a choice the user
 * has made, not the absence of one, so the select must show its label — not a
 * blank control.
 *
 * This mounts the REAL USelect the panels use rather than asserting on the
 * panel's computed, because the constraint this guards lives in the select
 * itself: reka-ui's SelectItem (under USelect) refuses an empty-string value —
 * `''` is how its Select spells "cleared, show the placeholder" — and throws
 * the moment the list opens. A test against the computed alone would pass
 * while the dropdown crashed.
 */
function mountFilter(allId: unknown, open = false) {
  return mountSuspended(USelect, {
    props: {
      // What the panel binds when the store holds no status filter.
      modelValue: allId,
      items: [{ id: allId, name: 'All statuses' }, { id: 'Completed', name: 'Completed' }],
      labelKey: 'name',
      valueKey: 'id',
      defaultOpen: open,
    },
  })
}

describe('the all-statuses filter option', () => {
  it('renders its label when the tab opens unfiltered', async () => {
    expect((await mountFilter(ALL_STATUSES_OPTION.id)).text()).toBe('All statuses')
  })

  it('does not collide with a catalogue id', () => {
    // Catalogue ids for this enum-backed catalogue are the backend's enum
    // names, so the sentinel must not look like one.
    expect(ALL_STATUSES_OPTION.id).toMatch(/^__.*__$/)
  })

  it('opens its list with the sentinel as the chosen option', async () => {
    const w = await mountFilter(ALL_STATUSES_OPTION.id, true)
    // The list is teleported, so it is read from the document.
    const checked = document.querySelector('[role="option"][data-state="checked"]')
    expect(checked?.textContent?.trim()).toBe('All statuses')
    w.unmount()
  })

  it('would also render with a null sentinel, which only the model type rules out', async () => {
    // Pins what the constants' comments say about `null`: the select itself
    // shows and checks a `null`-valued option, so the reason the sentinel is a
    // string is USelect's model type (no `null`), not the rendering. If this
    // ever renders blank, those comments gain a second reason.
    const w = await mountFilter(null, true)
    expect(w.text()).toBe('All statuses')
    expect(document.querySelector('[role="option"][data-state="checked"]')?.textContent?.trim()).toBe('All statuses')
    w.unmount()
  })

  it('would break the list if the sentinel were ever emptied', async () => {
    // Pins the reason the sentinel is non-empty. If reka-ui ever accepts an
    // empty value, this fails and the constant's comment can be revisited.
    await expect(mountFilter('', true)).rejects.toThrow(/empty string/)
  })
})
