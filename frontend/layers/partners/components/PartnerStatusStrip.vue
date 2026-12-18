<script setup lang="ts">
/**
 * PartnerStatusStrip — the strip heading the partner rail: can this partner be
 * used, and if not, what stands in the way. It folds the old page-wide status
 * banner (Suspended / Archived) and the onboarding strip into one slot.
 *
 * The words come from `deriveStatusStrip`, which builds on `deriveOnboarding`,
 * so the strip and the onboarding block never disagree. Two lines on purpose:
 * the count is the headline, the next step and its cost the detail.
 */
import type { PartnerDetail } from '~~/layers/partners/types/partner'
import { deriveStatusStrip, type StatusStripTone } from '~~/layers/partners/constants/partner-onboarding'

const props = defineProps<{ partner: PartnerDetail }>()

const strip = computed(() => deriveStatusStrip(props.partner))

const TONE: Record<StatusStripTone, { cls: string, subCls: string }> = {
  success: {
    cls: 'border-emerald-200 bg-emerald-50 text-emerald-700 dark:border-emerald-900/50 dark:bg-emerald-950/30 dark:text-emerald-300',
    subCls: 'text-emerald-600/80 dark:text-emerald-400/70',
  },
  warn: {
    cls: 'border-amber-200 bg-amber-50 text-amber-700 dark:border-amber-900/50 dark:bg-amber-950/30 dark:text-amber-300',
    subCls: 'text-amber-600/80 dark:text-amber-400/70',
  },
  neutral: {
    cls: 'border-surface-200 bg-surface-100 text-surface-600 dark:border-surface-700 dark:bg-surface-900/40 dark:text-surface-300',
    subCls: 'text-surface-500 dark:text-surface-400',
  },
}
</script>

<template>
  <div
    data-test="partner-status-strip"
    :data-tone="strip.tone"
    class="flex items-start gap-2 border-b px-5 py-2.5 text-[13px] font-semibold"
    :class="TONE[strip.tone].cls"
  >
    <UIcon :name="strip.icon" class="mt-0.5 shrink-0 text-sm opacity-80" />
    <div class="min-w-0">
      <p>{{ strip.title }}</p>
      <p v-if="strip.sub" data-test="strip-sub" class="mt-0.5 text-xs font-normal" :class="TONE[strip.tone].subCls">{{ strip.sub }}</p>
    </div>
  </div>
</template>
