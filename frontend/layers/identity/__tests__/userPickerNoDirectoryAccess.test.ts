import { describe, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { defineComponent, h } from 'vue'

import UserPicker from '~~/layers/identity/components/UserPicker.vue'

/**
 * What the picker says when the caller cannot read the people directory, and
 * where it says it.
 *
 * A FORM HAS ROOM FOR THE REASON; A FILTER ROW DOES NOT. `hideLabel` exists so
 * this control matches the height of the plain inputs beside it, and a note
 * stacked under the box puts that difference back, below rather than above. So
 * under `hideLabel` the same sentence moves into a tooltip on the wrapper — the
 * wrapper rather than the input, because the input is `disabled` in exactly this
 * case and a disabled control receives no pointer events.
 *
 * DROPPING IT ENTIRELY WOULD BE WORSE, which is why these assert the tooltip is
 * present rather than only that the note is gone. On the interaction feed the
 * server resolves actor names for anyone holding `srm:interactions.read`, with no
 * directory permission involved, so the names are already on screen; a box saying
 * only "Unavailable" beside a column of them reads as broken rather than barred.
 */
const hasPermission = vi.hoisted(() => vi.fn(() => false))

vi.mock('~~/layers/identity/composables/useIdentityAdmin', () => ({
  useIdentityAdmin: () => ({ listUsers: () => Promise.resolve({ items: [], totalCount: 0 }) }),
}))

mockNuxtImport('useMyAccess', () => () => ({ hasPermission }))

const InputMenuStub = defineComponent({
  props: { modelValue: { type: Object, default: null }, disabled: Boolean, placeholder: String },
  setup: (props) => () => h('div', { class: 'stub', 'data-disabled': String(props.disabled) }, props.placeholder),
})
const AppStatusChip = defineComponent({ template: '<span />' })

function mountPicker(hideLabel: boolean, canSearch = false) {
  hasPermission.mockReturnValue(canSearch)

  return mount(UserPicker, {
    props: { label: 'Person', hideLabel },
    global: { stubs: { UInputMenu: InputMenuStub, AppStatusChip } },
  })
}

/**
 * The tooltips that would actually show. `UTooltip` is stubbed suite-wide
 * (tests/helpers/stub-tooltip.ts) to render its trigger in place with its
 * props kept; one with no `text` never opens, so only those carrying text count.
 */
const tooltipped = (w: ReturnType<typeof mountPicker>) =>
  w.findAllComponents({ name: 'UTooltip' }).filter((t) => !!t.props('text'))

const REASON = 'You do not have access to the people directory'

describe('UserPicker without directory access', () => {
  it('keeps the stacked note in a form, where the reason has room', () => {
    const wrapper = mountPicker(false)

    expect(wrapper.text()).toContain(REASON)
    expect(wrapper.find('p').exists()).toBe(true)
  })

  it('drops the stacked note in a filter row, so the control stays one line', () => {
    const wrapper = mountPicker(true)

    expect(wrapper.text()).not.toContain(REASON)
  })

  it('moves the reason into a tooltip there rather than losing it', () => {
    expect(tooltipped(mountPicker(true))).toHaveLength(1)
  })

  it('binds no tooltip when the caller can search', () => {
    expect(tooltipped(mountPicker(true, true))).toHaveLength(0)
  })

  it('binds no tooltip in a form, where the note carries the reason', () => {
    expect(tooltipped(mountPicker(false))).toHaveLength(0)
  })

  /**
   * The tooltip goes on the wrapper because the thing it explains is disabled, and
   * a disabled control receives no pointer events. If it ever moves onto the input
   * it will stop firing without any test noticing, so the pairing is pinned here.
   */
  it('puts the tooltip on a wrapper, not on the disabled input', () => {
    const wrapper = mountPicker(true)

    const [tooltip] = tooltipped(wrapper)
    expect(tooltip!.props('text')).toContain(REASON)
    // The trigger the tooltip wraps is the enabled wrapper span, which holds
    // the disabled input rather than being it.
    const trigger = tooltip!.element as HTMLElement
    expect(trigger.tagName).toBe('SPAN')
    expect(trigger.getAttribute('data-disabled')).toBeNull()
    expect(trigger.querySelector('[data-disabled="true"]')).not.toBeNull()
  })
})
