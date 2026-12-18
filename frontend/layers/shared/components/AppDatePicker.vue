<script setup lang="ts">
/**
 * AppDatePicker — replaces PrimeVue's DatePicker with the same contract the
 * call sites relied on: a `Date | null` v-model, `dd M yy` display (plus
 * ` HH:mm` with `show-time`), a calendar icon inside the field, an optional
 * Today/Clear bar and optional 24h time. The calendar is Nuxt UI's UCalendar
 * in a UPopover; nested in a filter UPopover, reka treats it as a child layer,
 * so picking a day or pressing Escape closes only the calendar.
 */
import { Time } from '@internationalized/date'
import { formatPickerDate, fromCalendarDate, toCalendarDate } from '../utils/datePickerFormat'

// UPopover renders no element of its own, so a call site's class (width) goes
// on the field.
defineOptions({ inheritAttrs: false })

const props = withDefaults(defineProps<{
  modelValue: Date | null
  placeholder?: string
  showTime?: boolean
  showButtonBar?: boolean
  invalid?: boolean
  disabled?: boolean
  size?: 'sm' | 'md'
}>(), {
  placeholder: undefined,
  showTime: false,
  showButtonBar: false,
  invalid: false,
  disabled: false,
  size: 'md',
})

const emit = defineEmits<{ 'update:modelValue': [value: Date | null] }>()

const open = ref(false)
const field = ref<{ inputRef?: HTMLInputElement | null } | null>(null)

// UPopover has no `disabled` prop (reka's PopoverRoot renders no element to
// carry one), so a disabled picker is gated here: it never opens, and an open
// calendar closes the moment the picker becomes disabled.
const isOpen = computed({
  get: () => open.value && !props.disabled,
  set: (v: boolean) => { open.value = v && !props.disabled },
})

// Reka's default close auto-focus lands on <body> here (the trigger is the
// input inside UInput's wrapper), so a surrounding modal needed a second
// Escape; we refocus the field instead. Like reka's own non-modal popover, we
// skip that when the calendar closed because the user clicked or tabbed
// elsewhere — otherwise focus would be yanked back out of the field they chose.
let interactedOutside = false
const content = {
  onInteractOutside: () => { interactedOutside = true },
  onCloseAutoFocus(e: Event) {
    e.preventDefault()
    if (!interactedOutside) field.value?.inputRef?.focus()
  },
}
// Reset on open, not in onCloseAutoFocus: reka fires close auto-focus more
// than once per close, and a reset there lets the second call refocus anyway.
watch(open, (v) => { if (v) interactedOutside = false })

// ArrowDown, Enter and Space open the calendar, as they did PrimeVue's. Enter
// is also prevented so it does not submit a surrounding form.
const OPEN_KEYS = new Set(['ArrowDown', 'Enter', ' '])
function onFieldKeydown(e: KeyboardEvent) {
  if (!OPEN_KEYS.has(e.key) || props.disabled) return
  e.preventDefault()
  isOpen.value = true
}
const display = computed(() => formatPickerDate(props.modelValue, props.showTime))
const calendarValue = computed(() => toCalendarDate(props.modelValue))
const time = computed(() => {
  const d = props.modelValue
  return d ? new Time(d.getHours(), d.getMinutes()) : new Time(0, 0)
})

// UCalendar's model type is a union over range/multiple modes; this picker is single-date.
function onPick(value: unknown) {
  if (!value || typeof value !== 'object' || !('year' in value)) return
  emit('update:modelValue', fromCalendarDate(value as Parameters<typeof fromCalendarDate>[0], props.modelValue))
  if (!props.showTime) open.value = false
}

// UInputTime's model is a union over its range mode; this field is a single time.
function onTime(value: unknown) {
  if (!value || typeof value !== 'object' || !('hour' in value)) return
  const { hour, minute } = value as Time
  const next = new Date(props.modelValue ?? new Date())
  next.setHours(hour, minute, 0, 0)
  emit('update:modelValue', next)
}

function today() {
  const now = new Date()
  emit('update:modelValue', props.showTime ? now : new Date(now.getFullYear(), now.getMonth(), now.getDate()))
  open.value = false
}

function clear() {
  emit('update:modelValue', null)
  open.value = false
}
</script>

<template>
  <UPopover v-model:open="isOpen" :content="content">
    <UInput
      ref="field"
      :model-value="display"
      :placeholder="placeholder"
      :disabled="disabled"
      :size="size"
      :color="invalid ? 'error' : undefined"
      :highlight="invalid"
      readonly
      trailing-icon="i-lucide-calendar"
      data-test="date-picker-trigger"
      :class="['w-full', $attrs.class]"
      :ui="{ base: 'cursor-pointer', trailing: 'pointer-events-none' }"
      @keydown="onFieldKeydown"
    />
    <template #content>
      <UCalendar :model-value="calendarValue" size="sm" @update:model-value="onPick" />
      <!-- 24h like the field's HH:mm; a native time input follows the OS locale (AM/PM on en-US). -->
      <UInputTime
        v-if="showTime"
        :model-value="time"
        :hour-cycle="24"
        size="sm"
        aria-label="Time"
        data-test="date-picker-time"
        class="mt-2 w-full"
        @update:model-value="onTime"
      />
      <div v-if="showButtonBar" class="mt-2 flex justify-between border-t border-default pt-2">
        <UButton label="Today" variant="ghost" color="neutral" size="xs" data-test="date-picker-today" @click="today" />
        <UButton label="Clear" variant="ghost" color="neutral" size="xs" data-test="date-picker-clear" @click="clear" />
      </div>
    </template>
  </UPopover>
</template>
