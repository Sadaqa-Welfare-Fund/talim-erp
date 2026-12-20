<!-- Copied from sadaqa_erp/frontends/erp-web/layers/shared/components/ledger/LedgerMetric.vue @ be50a83a (2026-09-29); sadaqa evolves it independently. -->
<script setup lang="ts">
import { figureParts, isZeroFigure } from '../../utils/ledgerFigure'

/**
 * LedgerMetric — one cell of a metric band.
 *
 * The anatomy is label → figure → note, top to bottom, which is the order the
 * eye wants: what am I looking at, what is it, what does that mean. The old
 * stat tile put a coloured icon bubble first and the label last, so the first
 * thing read was decoration and the last thing read was the only word that
 * identified the number.
 *
 * ZERO IS NOT A VALUE HERE. A count of nothing rendered at full ink weight is
 * a loud way of saying nothing, and on a dashboard for an organisation that
 * hasn't been populated yet it produces the wall of confident zeroes this
 * surface was rebuilt to fix. A zero drops to the rule colour and the note
 * says, in words, what the zero means. `unknown` goes further: when the source
 * failed we hatch the figure rather than print a zero we cannot stand behind.
 */
interface Props {
  label: string
  /** Pre-formatted display value. Ratios ("12 / 3") are split on the slash. */
  value: number | string
  /** One short line under the figure saying what the number means today. */
  note?: string
  to?: string
  loading?: boolean
  /** The source failed — show the field as unestablished, not as zero. */
  unknown?: boolean
  /** Raises the figure to the attention colour. Use only for act-on-me counts. */
  tone?: 'ink' | 'flash' | 'alert'
  /**
   * talim divergence: an optional Iconify name printed small before the label,
   * in `iconClass` ink — no tile. Talim keeps its entity palette for icons, so
   * a metric can say which part of the app it counts.
   */
  icon?: string
  iconClass?: string
  /**
   * talim divergence: given (true or false), the cell is a TOGGLE button with
   * its state in `aria-pressed` — a strip that drives a filter. Left undefined
   * the cell is a plain block, or a link when `to` is set.
   */
  pressed?: boolean
}

const props = withDefaults(defineProps<Props>(), {
  // Explicit undefined defaults satisfy sadaqa's vue/require-default-prop lint.
  note: undefined,
  to: undefined,
  loading: false,
  unknown: false,
  tone: 'ink',
  icon: undefined,
  iconClass: 'text-surface-500 dark:text-surface-400',
  pressed: undefined,
})

/**
 * A ratio is two figures and a separator, not one string — the separator has
 * to sit back so the two numbers read as a pair being compared rather than as
 * a date. Anything without a slash passes straight through.
 */
const parts = computed(() => figureParts(props.value))

const isZero = computed(() => !props.unknown && isZeroFigure(props.value))

// talim divergence: a zero sets back to surface-400 / dark 500, not the rule
// colour (300 / 600). The rule colour measured 2.1:1 on the white sheet and
// 1.8:1 on the dark one — set back past legibility; these clear 3:1.
const figureClass = computed(() => {
  if (isZero.value) return 'text-surface-400 dark:text-surface-500'
  if (props.tone === 'alert') return 'ledger-ink-alert'
  if (props.tone === 'flash') return 'ledger-ink-flash'
  return 'text-surface-900 dark:text-surface-100'
})

const toggle = computed(() => !props.to && props.pressed !== undefined)
const Wrapper = computed(() => (props.to ? resolveComponent('NuxtLink') : toggle.value ? 'button' : 'div'))
const interactive = computed(() => Boolean(props.to) || toggle.value)
</script>

<template>
  <component
    :is="Wrapper"
    :to="to"
    :type="toggle ? 'button' : undefined"
    :aria-pressed="toggle ? String(pressed) : undefined"
    class="ledger-cell block no-underline px-4 py-4 sm:px-5 sm:py-5"
    :class="[
      interactive ? 'ledger-cell-link group' : '',
      toggle ? 'w-full cursor-pointer text-left focus-visible:outline-2 focus-visible:outline-primary-500' : '',
      pressed ? 'bg-primary-50 ring-2 ring-inset ring-primary-500 dark:bg-primary-950/40' : '',
    ]"
  >
    <span
      class="ledger-label flex items-center gap-1.5 text-surface-500 dark:text-surface-400 transition-colors"
      :class="interactive ? 'group-hover:text-primary-700 dark:group-hover:text-primary-400' : ''"
    >
      <UIcon v-if="icon" :name="icon" class="size-3.5 shrink-0" :class="iconClass" aria-hidden="true" />
      <span>{{ label }}</span>
    </span>

    <USkeleton v-if="loading" class="mt-3" style="height:2.25rem;width:3.5rem" />

    <!--
      Hatched, not blank and not "0". A blank cell reads as a rendering fault
      and a zero reads as a fact; neither is true when the request failed.
    -->
    <!-- talim divergence: `status`, not `img`, so the unestablished figure is
         announced when a failed read replaces it; the text is for readers. -->
    <span
      v-else-if="unknown"
      class="ledger-hatch block h-9 w-16 mt-3"
      role="status"
      aria-label="Not available"
    ><span class="sr-only">Not available</span></span>

    <span
      v-else
      class="ledger-figure block text-fig sm:text-fig-lg mt-3"
      :class="figureClass"
    >
      <template v-for="(part, i) in parts" :key="i">
        <!--
          The separator sets back but is NOT hidden from assistive tech: "12 3"
          and "12 / 3" are different claims, and the label above ("Employees /
          contractors") only names the pair, it doesn't join them.
        -->
        <span
          v-if="i > 0"
          class="text-surface-400 dark:text-surface-500 px-0.5"
        >/</span>{{ part }}
      </template>
    </span>

    <span
      v-if="note"
      class="block text-xs leading-snug text-surface-500 dark:text-surface-400 mt-2.5"
    >{{ note }}</span>
  </component>
</template>