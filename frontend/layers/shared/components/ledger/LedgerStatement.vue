<!-- Copied from sadaqa_erp/frontends/erp-web/layers/shared/components/ledger/LedgerStatement.vue @ be50a83a (2026-09-29); sadaqa evolves it independently. -->
<script setup lang="ts">
/**
 * LedgerStatement — a short block of plain record, used for empty and error
 * states.
 *
 * This is the direct replacement for AppEmptyState on a ledger surface, and it
 * is deliberately not centred, not illustrated, and not tall. The panel it
 * replaces spent roughly 200px of the dashboard's most valuable vertical space
 * drawing a large icon in the middle of a box in order to say "nothing here" —
 * on a dashboard whose most common real state is exactly that. An empty queue
 * is good news and should occupy the space good news deserves: one line.
 *
 * `tone` shifts the left mark and the label, never the body text: an error and
 * an all-clear are the same shape of statement, and the reader should be able
 * to tell them apart from three metres without reading either.
 *
 * talim divergence: an `alert` statement is a live `role="status"` region, so
 * a failure that replaces a list is announced, not only drawn.
 */
interface Props {
  /** Small-caps kicker naming the kind of statement. */
  label: string
  /**
   * Optional in talim: AppEmptyState prints through this component and many of
   * its callers give a title only, so a missing body drops the line rather
   * than leaving an empty paragraph under the label.
   */
  body?: string
  tone?: 'neutral' | 'flash' | 'alert'
  /**
   * Tighter padding for statements set inside another frame (a table's empty
   * row, a card) — sadaqa's AppEmptyState `compact`.
   */
  dense?: boolean
}

const props = withDefaults(defineProps<Props>(), { body: undefined, tone: 'neutral', dense: false })

const markClass = computed(() => ({
  neutral: 'bg-primary-700 dark:bg-primary-400',
  flash: 'ledger-bar-flash',
  alert: 'ledger-bar-alert',
}[props.tone]))

const labelClass = computed(() => ({
  neutral: 'text-surface-500 dark:text-surface-400',
  flash: 'ledger-ink-flash',
  alert: 'ledger-ink-alert',
}[props.tone]))
</script>

<template>
  <div
    class="flex items-stretch gap-3.5 border rule-hair bg-surface-100/70 dark:bg-surface-800/60 text-left"
    :class="dense ? 'px-3.5 py-2.5' : 'px-4 py-3.5'"
    :role="tone === 'alert' ? 'status' : undefined"
  >
    <!-- Decorative: `label` already names the tone in words. -->
    <span class="w-[3px] shrink-0" :class="markClass" aria-hidden="true" />
    <div class="min-w-0">
      <span class="ledger-label block" :class="labelClass">{{ label }}</span>
      <p v-if="body" class="text-body leading-relaxed text-surface-600 dark:text-surface-300 mt-1">
        {{ body }}
      </p>
      <div v-if="$slots.action" class="mt-2">
        <slot name="action" />
      </div>
    </div>
  </div>
</template>
