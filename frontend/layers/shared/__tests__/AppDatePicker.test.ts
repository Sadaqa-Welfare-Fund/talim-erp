// @vitest-environment nuxt
import { afterEach, describe, expect, it } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { UModal, UPopover } from '#components'
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import AppDatePicker from '~~/layers/shared/components/AppDatePicker.vue'

// The identity layer's `auth.global` middleware calls the real `useAuth()`,
// which never settles in the nuxt environment (see UserMenu.test.ts).
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

afterEach(() => {
  document.body.innerHTML = ''
})

/** The day cell for `day` in the open calendar, which the popover portals into `document.body`. */
const dayCell = (day: number) =>
  [...document.body.querySelectorAll<HTMLElement>('[data-reka-calendar-cell-trigger]')]
    .find((c) => c.textContent?.trim() === String(day) && !c.hasAttribute('data-outside-view'))!

describe('AppDatePicker', () => {
  it('shows the value in dd M yy', async () => {
    const w = await mountSuspended(AppDatePicker, { props: { modelValue: new Date(2026, 8, 3) } })
    expect((w.find('input').element as HTMLInputElement).value).toBe('03 Sep 2026')
  })

  // Task due dates used to read `03-09-2026 14:05`; every picker now shares one format.
  it('shows date and 24-hour time as dd M yy HH:mm with show-time', async () => {
    const w = await mountSuspended(AppDatePicker, { props: { modelValue: new Date(2026, 8, 3, 14, 5), showTime: true } })
    expect((w.find('input').element as HTMLInputElement).value).toBe('03 Sep 2026 14:05')
  })

  it('the time field keeps the day and sets HH:mm', async () => {
    const w = await mountSuspended(AppDatePicker, {
      props: { modelValue: new Date(2026, 8, 3, 9, 30), showTime: true },
      attachTo: document.body,
    })
    await w.find('[data-test="date-picker-trigger"]').trigger('click')
    await flushPromises()
    const hour = document.body.querySelector<HTMLElement>('[data-test="date-picker-time"] [data-reka-time-field-segment="hour"]')!
    expect(hour.textContent?.trim()).toBe('09')
    hour.focus()
    hour.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp', bubbles: true }))
    await flushPromises()
    expect(w.emitted('update:modelValue')?.[0]).toEqual([new Date(2026, 8, 3, 10, 30)])
    w.unmount()
  })

  // PrimeVue ran hour-format="24" and the field reads HH:mm; a native time
  // input follows the OS locale and showed 12h AM/PM on en-US machines.
  it('the time field is 24-hour, with no AM/PM segment', async () => {
    const w = await mountSuspended(AppDatePicker, {
      props: { modelValue: new Date(2026, 8, 3, 17, 45), showTime: true },
      attachTo: document.body,
    })
    await w.find('[data-test="date-picker-trigger"]').trigger('click')
    await flushPromises()
    const root = document.body.querySelector<HTMLElement>('[data-test="date-picker-time"]')!
    expect(root.querySelector('[data-reka-time-field-segment="hour"]')?.textContent?.trim()).toBe('17')
    expect(root.querySelector('[data-reka-time-field-segment="dayPeriod"]')).toBeNull()
    w.unmount()
  })

  it('shows the placeholder when empty', async () => {
    const w = await mountSuspended(AppDatePicker, { props: { modelValue: null, placeholder: 'From' } })
    expect(w.find('input').attributes('placeholder')).toBe('From')
  })

  it('marks an invalid field with app-invalid, which forms scroll to', async () => {
    const w = await mountSuspended(AppDatePicker, { props: { modelValue: null, invalid: true } })
    expect(w.find('input').classes()).toContain('app-invalid')
  })

  it('Clear in the button bar emits null', async () => {
    const w = await mountSuspended(AppDatePicker, {
      props: { modelValue: new Date(2026, 8, 3), showButtonBar: true },
      attachTo: document.body,
    })
    await w.find('[data-test="date-picker-trigger"]').trigger('click')
    await flushPromises()
    const clear = document.querySelector<HTMLButtonElement>('[data-test="date-picker-clear"]')!
    clear.click()
    expect(w.emitted('update:modelValue')?.[0]).toEqual([null])
    w.unmount()
  })

  it('picking a day emits a local Date and closes the calendar', async () => {
    const w = await mountSuspended(AppDatePicker, {
      props: { modelValue: new Date(2026, 8, 3) },
      attachTo: document.body,
    })
    await w.find('[data-test="date-picker-trigger"]').trigger('click')
    await flushPromises()
    dayCell(17).click()
    await flushPromises()
    expect(w.emitted('update:modelValue')?.[0]).toEqual([new Date(2026, 8, 17)])
    expect(document.body.querySelector('[data-reka-calendar-cell-trigger]')).toBeNull()
    w.unmount()
  })

  // The filter popovers hold date ranges: picking a day inside the nested
  // calendar must not read as a click outside the filter popover.
  it('inside a popover, picking a day and Escape close only the calendar', async () => {
    const outerOpen = ref(true)
    const value = ref<Date | null>(new Date(2026, 8, 3))
    const Host = defineComponent({
      setup: () => () =>
        h(UPopover, { 'open': outerOpen.value, 'onUpdate:open': (v: boolean) => (outerOpen.value = v) }, {
          default: () => h('button', { 'data-test': 'outer-trigger' }, 'Filters'),
          content: () => h('div', { 'data-test': 'outer-content' }, [
            h(AppDatePicker, { 'modelValue': value.value, 'onUpdate:modelValue': (v: Date | null) => (value.value = v) }),
          ]),
        }),
    })
    const w = await mountSuspended(Host, { attachTo: document.body })
    await flushPromises()
    const trigger = document.querySelector<HTMLElement>('[data-test="outer-content"] [data-test="date-picker-trigger"]')!
    trigger.click()
    await flushPromises()
    const cell = dayCell(17)
    cell.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }))
    cell.click()
    await flushPromises()
    expect(value.value).toEqual(new Date(2026, 8, 17))
    expect(outerOpen.value).toBe(true)

    trigger.click()
    await flushPromises()
    expect(document.body.querySelector('[data-reka-calendar-cell-trigger]')).not.toBeNull()
    document.activeElement?.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
    await flushPromises()
    expect(document.body.querySelector('[data-reka-calendar-cell-trigger]')).toBeNull()
    expect(outerOpen.value).toBe(true)
    document.body.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }))
    document.body.click()
    await flushPromises()
    expect(outerOpen.value).toBe(false)
    w.unmount()
  })

  // Task and project create modals hold pickers. While a modal is open reka
  // disables pointer events outside it; the calendar is a child layer of the
  // modal, so it stays usable and does not count as a click outside.
  it('inside a modal, picking a day and Escape leave the modal open', async () => {
    const modalOpen = ref(true)
    const value = ref<Date | null>(new Date(2026, 8, 3, 9, 30))
    const Host = defineComponent({
      setup: () => () =>
        h(UModal, { 'open': modalOpen.value, 'title': 'Task', 'content': keepOpenOnOutsideClick, 'onUpdate:open': (v: boolean) => (modalOpen.value = v) }, {
          body: () => h(AppDatePicker, { 'modelValue': value.value, 'showTime': true, 'onUpdate:modelValue': (v: Date | null) => (value.value = v) }),
        }),
    })
    const w = await mountSuspended(Host, { attachTo: document.body })
    await flushPromises()
    await new Promise((r) => setTimeout(r, 0))
    const trigger = document.querySelector<HTMLElement>('[role="dialog"] [data-test="date-picker-trigger"]')!
    trigger.click()
    await flushPromises()
    const cell = dayCell(17)
    cell.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }))
    cell.click()
    await flushPromises()
    // A show-time picker keeps the time of day and stays open for the time field.
    expect(value.value).toEqual(new Date(2026, 8, 17, 9, 30))
    expect(modalOpen.value).toBe(true)

    document.activeElement?.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
    await flushPromises()
    expect(document.body.querySelector('[data-reka-calendar-cell-trigger]')).toBeNull()
    expect(modalOpen.value).toBe(true)
    w.unmount()
  })
})

describe('AppDatePicker field click', () => {
  it('clicking the text field opens the calendar', async () => {
    const w = await mountSuspended(AppDatePicker, { props: { modelValue: new Date(2026, 8, 3) }, attachTo: document.body })
    await w.find('input').trigger('click')
    await flushPromises()
    expect(document.body.querySelector('[data-reka-calendar-cell-trigger]')).not.toBeNull()
    w.unmount()
  })

  it('ArrowDown on the focused field opens the calendar', async () => {
    const w = await mountSuspended(AppDatePicker, { props: { modelValue: new Date(2026, 8, 3) }, attachTo: document.body })
    await w.find('input').trigger('keydown', { key: 'ArrowDown' })
    await flushPromises()
    expect(document.body.querySelector('[data-reka-calendar-cell-trigger]')).not.toBeNull()
    w.unmount()
  })

  // Focus dropping to <body> made Escape need a second press to close a surrounding modal.
  it('returns focus to the field when the calendar closes', async () => {
    const w = await mountSuspended(AppDatePicker, { props: { modelValue: new Date(2026, 8, 3) }, attachTo: document.body })
    const input = w.find('input').element as HTMLInputElement
    await w.find('input').trigger('click')
    await flushPromises()
    dayCell(17).click()
    await flushPromises()
    await new Promise((r) => setTimeout(r, 50))
    expect(document.activeElement).toBe(input)
    w.unmount()
  })
})

describe('AppDatePicker disabled', () => {
  // ProjectForm's "Ongoing" disables the end date; the calendar icon inside the
  // field must not open it and write a date anyway.
  it('neither the field nor its calendar icon opens the calendar', async () => {
    const w = await mountSuspended(AppDatePicker, { props: { modelValue: null, disabled: true }, attachTo: document.body })
    // Dispatched directly: VTU's trigger() skips disabled elements, a user's pointer need not.
    for (const el of [w.find('[data-slot="trailing"]').element, w.find('input').element]) {
      el.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }))
      el.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    }
    await flushPromises()
    expect(document.body.querySelector('[data-reka-calendar-cell-trigger]')).toBeNull()
    w.unmount()
  })

  it('an open calendar closes when the picker becomes disabled', async () => {
    const w = await mountSuspended(AppDatePicker, { props: { modelValue: null }, attachTo: document.body })
    await w.find('input').trigger('click')
    await flushPromises()
    expect(document.body.querySelector('[data-reka-calendar-cell-trigger]')).not.toBeNull()
    await w.setProps({ disabled: true })
    await flushPromises()
    expect(document.body.querySelector('[data-reka-calendar-cell-trigger]')).toBeNull()
    w.unmount()
  })
})

describe('AppDatePicker keyboard and ARIA', () => {
  it.each(['Enter', ' '])('%j on the field opens the calendar', async (key) => {
    const w = await mountSuspended(AppDatePicker, { props: { modelValue: new Date(2026, 8, 3) }, attachTo: document.body })
    await w.find('input').trigger('keydown', { key })
    await flushPromises()
    expect(document.body.querySelector('[data-reka-calendar-cell-trigger]')).not.toBeNull()
    w.unmount()
  })

  it('the field announces a dialog popup and whether it is open', async () => {
    const w = await mountSuspended(AppDatePicker, { props: { modelValue: new Date(2026, 8, 3) }, attachTo: document.body })
    const input = w.find('input')
    expect(input.attributes('aria-haspopup')).toBe('dialog')
    expect(input.attributes('aria-expanded')).toBe('false')
    await input.trigger('click')
    await flushPromises()
    expect(input.attributes('aria-expanded')).toBe('true')
    w.unmount()
  })
})

describe('AppDatePicker focus on close', () => {
  // Clicking into another field while the calendar is open must leave focus
  // there — only Escape or a pick hands it back to the date field.
  it('does not pull focus back after a click into another field', async () => {
    const Host = defineComponent({
      setup: () => () => h('div', [
        h(AppDatePicker, { modelValue: new Date(2026, 8, 3) }),
        h('input', { 'data-test': 'other' }),
      ]),
    })
    const w = await mountSuspended(Host, { attachTo: document.body })
    await w.find('[data-test="date-picker-trigger"]').trigger('click')
    await flushPromises()
    await new Promise((r) => setTimeout(r, 0))
    expect(document.body.querySelector('[data-reka-calendar-cell-trigger]')).not.toBeNull()
    const other = w.find('[data-test="other"]').element as HTMLInputElement
    other.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }))
    other.focus()
    other.click()
    await flushPromises()
    await new Promise((r) => setTimeout(r, 120))
    expect(document.body.querySelector('[data-reka-calendar-cell-trigger]')).toBeNull()
    expect(document.activeElement).toBe(other)
    w.unmount()
  })
})
