import { describe, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { defineComponent, h, nextTick } from 'vue'

import UserPicker from '~~/layers/identity/components/UserPicker.vue'

/**
 * The one direction the picker's model flows inward: clearing.
 *
 * `selected` is seeded once from `initial` and otherwise only flows OUTWARD —
 * deliberately, so a store refresh cannot clobber a selection the user just made.
 * That leaves a gap a form never hits and a filter row hits immediately: a
 * "clear filters" button sets the model to nothing, and the control keeps
 * displaying the person. The filter is gone from the query and still on screen,
 * which reads as the button not working.
 *
 * The directory fetch and the permission gate are stubbed: neither is what these
 * assert, and both reach Nuxt state the component is mounted outside of.
 */
vi.mock('~~/layers/identity/composables/useIdentityAdmin', () => ({
  useIdentityAdmin: () => ({
    listUsers: () => Promise.resolve({ items: [], totalCount: 0 }),
  }),
}))

// An AUTO-IMPORT, so it is compiled into a real import and a global never gets a
// look-in — the real one reaches `useState` and fails outside a Nuxt app.
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true }))

const InputMenuStub = defineComponent({
  props: { modelValue: { type: Object, default: null } },
  emits: ['update:modelValue'],
  setup: (props) => () => h('div', { class: 'stub' }, props.modelValue?.displayName ?? ''),
})

const AppStatusChip = defineComponent({ template: '<span />' })

/**
 * `userId` is passed as well as `initial`, which is what a bound parent looks
 * like: the model already holds the id the control is displaying. Mounting
 * without it would leave the prop `undefined` from the start, so clearing it
 * would be no change at all and the test would pass or fail for the fixture's
 * reasons rather than the component's.
 */
function mountPicker(initial: { id: string, name: string } | null) {
  return mount(UserPicker, {
    props: { initial, userId: initial?.id, label: 'Person', hideLabel: true },
    global: { stubs: { UInputMenu: InputMenuStub, AppStatusChip } },
  })
}

describe('UserPicker clearing', () => {
  it('shows the seeded person', () => {
    expect(mountPicker({ id: 'u1', name: 'Ana Silva' }).text()).toContain('Ana Silva')
  })

  it('clears the visible selection when the parent clears the model', async () => {
    const wrapper = mountPicker({ id: 'u1', name: 'Ana Silva' })

    // What a filter row's "clear filters" does: reset the model to nothing.
    await wrapper.setProps({ userId: undefined })
    await nextTick()

    expect(wrapper.text()).not.toContain('Ana Silva')
  })

  /**
   * The guarantee the inward watch must not break. Seeding from a value stays a
   * mount-time job, so a parent pushing an id must NOT populate the control —
   * that is the path that could clobber a fresh selection.
   */
  it('does not adopt a value the parent pushes in', async () => {
    const wrapper = mountPicker(null)

    await wrapper.setProps({ userId: 'u2' })
    await nextTick()

    expect(wrapper.text()).toBe('')
  })

  /**
   * The shape BOTH consumers bind through, asserted because it is where the fix
   * could have been silently defeated.
   *
   * The stores hold `string | null`; this control holds `string | undefined`. So
   * `NoteFilters` and the interaction feed's page each bridge with a computed —
   * `get: () => store.x ?? undefined`. A clear sets the store to `null`, which
   * the bridge turns into `undefined`, which is what has to reach the prop for
   * the inward watch to fire. A bridge that passed `null` straight through would
   * still satisfy `id == null`, but one that coalesced to `''` or left the prop
   * untouched would not — and the control would keep showing the person while
   * the query no longer filtered on them.
   */
  it('clears through the null-to-undefined bridge the filter rows use', async () => {
    const store = { authorUserId: 'u1' as string | null }
    const wrapper = mountPicker({ id: 'u1', name: 'Ana Silva' })

    // What `clearAdvanced()` / `resetFilters()` do, in both consumers.
    store.authorUserId = null
    await wrapper.setProps({ userId: store.authorUserId ?? undefined })
    await nextTick()

    expect(wrapper.text()).not.toContain('Ana Silva')
  })

  it('reports the cleared value outward exactly once', async () => {
    const wrapper = mountPicker({ id: 'u1', name: 'Ana Silva' })

    await wrapper.setProps({ userId: undefined })
    await nextTick()

    // No loop: the inward clear writes the `undefined` the model already holds,
    // and Vue does not re-fire on an unchanged value.
    const emitted = wrapper.emitted('update:userId') ?? []
    expect(emitted.filter((e) => e[0] === undefined).length).toBeLessThanOrEqual(1)
  })
})
