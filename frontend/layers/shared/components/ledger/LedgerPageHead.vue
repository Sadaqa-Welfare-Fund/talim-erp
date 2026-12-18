<!-- Copied from sadaqa_erp/frontends/erp-web/layers/shared/components/ledger/LedgerPageHead.vue @ be50a83a (2026-09-29); sadaqa evolves it independently. -->
<script setup lang="ts">
/**
 * LedgerPageHead — the masthead of a ledger surface.
 *
 * Replaces AppPageHeader inside `[data-ledger]`. Two things differ, and both
 * are the point:
 *
 *  - The title outranks the data again. AppPageHeader set the h1 at text-xl
 *    while stat tiles ran at text-3xl, so the page was quieter than the
 *    numbers on it. Condensed lets this run at 32–40px and still take less
 *    width than the old 20px title did.
 *  - The 3px rule underneath is what opens the document. Everything below it
 *    is understood as being *on* the sheet; the actions sit above the rule
 *    with the title because they act on the page, not on its contents.
 */
interface Props {
  title: string
  /** Short stat line, e.g. "23 active people across the organisation". */
  subtitle?: string
  /**
   * Talim addition: a one-line explainer for new users under the stat line.
   * AppPageHeader carries it and renders through this component, so without
   * it the explainer would be dropped from every list page.
   */
  description?: string
}

defineProps<Props>()
</script>

<template>
  <div class="rule-doc pb-3">
    <div class="flex items-end justify-between gap-x-6 gap-y-3 flex-wrap">
      <div class="min-w-0">
        <h1 class="ledger-head text-head-sm sm:text-head text-surface-900 dark:text-surface-100">
          {{ title }}
        </h1>
        <p v-if="subtitle" class="text-body leading-snug text-surface-500 dark:text-surface-400 mt-1.5">
          {{ subtitle }}
        </p>
        <p
          v-if="description"
          class="text-xs leading-relaxed text-surface-500 dark:text-surface-400 mt-1.5 max-w-2xl"
        >
          {{ description }}
        </p>
      </div>
      <div v-if="$slots.actions" class="flex items-center gap-2 shrink-0">
        <slot name="actions" />
      </div>
    </div>
  </div>
</template>
