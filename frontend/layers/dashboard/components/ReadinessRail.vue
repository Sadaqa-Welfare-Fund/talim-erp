<script setup lang="ts">
/**
 * ReadinessRail — partner posture, over ONE denominator declared once.
 *
 * THREE DIALS, THEN TWO BARS, and the split is the meaning: above, a full arc is
 * good; below, a full bar is bad. Two forms rather than one rule out the failure
 * an earlier version had, where six aligned bars mixed polarity and the reader
 * had to remember which half they were in.
 *
 * The dials share a denominator, so their arcs compare directly and the
 * denominator is stated once beneath them rather than three times.
 *
 * "Due diligence complete" is deliberately NOT here: it is a bucket of the
 * due-diligence axis, which has its own card drawn as the progression it is.
 * Showing it twice would state the same fact in two forms and leave a reader
 * wondering which was authoritative.
 */
import type { PartnerStatistics } from '~~/layers/partners/types/partner'
import type { RailRow } from './StatRail.vue'

const props = defineProps<{ partners: PartnerStatistics }>()

function bucket(axis: { id: string, count: number }[], id: string): number {
  return axis.find((b) => b.id === id)?.count ?? 0
}

const dials = computed(() => {
  const p = props.partners
  return [
    { key: 'active', label: 'Active', value: bucket(p.byStatus, 'Active') },
    { key: 'approved', label: 'Approved for\nnew projects', value: p.approvedForNewProjects },
    { key: 'mou', label: 'MoU signed', value: p.mouSigned },
  ]
})

/**
 * Only two of the five figures on this card can link: the partners list filters
 * on `status`, `mouSigned` and `riskLevel`, and has nothing for the approval
 * gate or "carries any red flag". A link landing on an unfiltered list hands the
 * reader the work it promised to do, so the rest carry no affordance at all.
 */
const atRisk = computed<RailRow[]>(() => {
  const p = props.partners
  return [
    { label: 'With red flags', value: p.flagged },
    {
      // Summing two buckets is legal ONLY because they belong to one partition:
      // High and Critical are disjoint by construction.
      label: 'High or critical',
      value: bucket(p.byRiskLevel, 'High') + bucket(p.byRiskLevel, 'Critical'),
      to: '/partners?riskLevel=High',
    },
  ]
})

/**
 * The finding in words, for the case where the notable thing is an absence. An
 * empty arc reads as "failed to render" rather than "measured, and it is none".
 */
const finding = computed<string | null>(() => {
  const p = props.partners
  if (p.total === 0) return null
  if (p.mouSigned === 0 && p.approvedForNewProjects === 0) {
    return 'No partner is approved or has a signed MoU.'
  }
  if (p.mouSigned === 0) return 'No partner has a signed MoU.'
  if (p.approvedForNewProjects === 0) return 'No partner is approved for new projects.'
  return null
})
</script>

<template>
  <AppCard>
    <header class="mb-4 flex items-baseline justify-between gap-3">
      <h2 class="flex items-center gap-2 text-2xs font-bold uppercase tracking-widest text-surface-500 dark:text-surface-400">
        <UIcon name="i-lucide-building-2" class="text-2xs text-blue-500" />
        Partner readiness
      </h2>
      <!-- Declared once for the card: all five figures count the same partners. -->
      <p class="shrink-0 text-2xs text-surface-400">of {{ partners.total }} partners</p>
    </header>

    <div class="flex items-start justify-around gap-2">
      <RatioDial
        v-for="dial in dials"
        :key="dial.key"
        :value="dial.value"
        :total="partners.total"
        :label="dial.label"
        intent="good"
      />
    </div>

    <!-- Below the rule the fill inverts: a long bar is bad. Different form as
         well as different colour, so the polarity cannot be misread. -->
    <hr class="my-4 border-surface-200 dark:border-surface-700">

    <StatRail :rows="atRisk" :total="partners.total" fill="danger" />

    <p v-if="finding" class="mt-3.5 text-[13px] text-surface-500 dark:text-surface-400">
      {{ finding }}
    </p>
  </AppCard>
</template>
