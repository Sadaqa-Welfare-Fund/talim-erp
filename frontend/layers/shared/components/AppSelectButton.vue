<script setup lang="ts">
/**
 * AppSelectButton — a segmented single-choice control, replacing PrimeVue's
 * SelectButton. Nuxt UI has no equivalent. It keeps SelectButton's props
 * (options / optionLabel / optionValue / allowEmpty) so call sites only
 * change the tag name, and exposes each option as a toggle button with
 * `aria-pressed` inside a named `role="group"`.
 *
 * Plain `<button>`s rather than a UFieldGroup of UButtons, printed as a row
 * of Ledger chips (ledger.css "Chips"): square, small-caps, 24px+ targets
 * (44px on coarse pointers). The chosen option is `ledger-chip-on` — filled
 * with ink, the strongest "you are here" the Ledger has, and one that spends
 * no colour — so the pressed state reads from its fill, not only from
 * `aria-pressed`. Adjacent chips share one rule (`not-first:border-s-0`).
 */
const props = withDefaults(defineProps<{
  modelValue: unknown
  options: unknown[]
  optionLabel?: string
  optionValue?: string
  /** PrimeVue default: clicking the selected option clears it. */
  allowEmpty?: boolean
  ariaLabel?: string
}>(), {
  optionLabel: undefined,
  optionValue: undefined,
  allowEmpty: true,
  ariaLabel: undefined,
})

const emit = defineEmits<{ 'update:modelValue': [value: unknown] }>()

function labelOf(o: unknown): string {
  return props.optionLabel ? String((o as Record<string, unknown>)[props.optionLabel]) : String(o)
}
function valueOf(o: unknown): unknown {
  return props.optionValue ? (o as Record<string, unknown>)[props.optionValue] : o
}
function isPressed(o: unknown): boolean {
  return valueOf(o) === props.modelValue
}

function pick(o: unknown) {
  const v = valueOf(o)
  if (v === props.modelValue) {
    if (props.allowEmpty) emit('update:modelValue', null)
    return
  }
  emit('update:modelValue', v)
}
</script>

<template>
  <div role="group" :aria-label="ariaLabel" class="inline-flex">
    <button
      v-for="(o, i) in options"
      :key="i"
      type="button"
      :aria-pressed="isPressed(o) ? 'true' : 'false'"
      class="ledger-chip relative cursor-pointer select-none not-first:border-s-0 focus-visible:z-[1]"
      :class="isPressed(o) ? 'ledger-chip-on' : ''"
      @click="pick(o)"
    >
      {{ labelOf(o) }}
    </button>
  </div>
</template>
