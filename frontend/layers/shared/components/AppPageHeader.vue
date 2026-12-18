<script setup lang="ts">
/**
 * AppPageHeader — the page masthead, printed by LedgerPageHead.
 *
 * Kept as the call-site API every page already uses; the look (condensed
 * uppercase title, 3px rule opening the sheet) is LedgerPageHead's. The bottom
 * margin stays here because sadaqa's pages stack content directly under the
 * header rather than in a Ledger band.
 */
interface Props {
  title: string
  /** Short stat line, e.g. "23 partners across your organisation". */
  subtitle?: string
  /** One-line explainer for new users — appears below the stat subtitle. */
  description?: string
}

defineProps<Props>()
</script>

<template>
  <LedgerPageHead :title="title" :subtitle="subtitle" :description="description" class="mb-6">
    <template v-if="$slots.actions" #actions>
      <slot name="actions" />
    </template>
  </LedgerPageHead>
</template>
