<script setup lang="ts">
/**
 * PartnerIdentity — who the partner is: avatar letter, the name as the page's
 * h1, "City · Country · Type", and the status, risk and approval chips. Heads
 * the partner rail, under the status strip. Ported from PartnerDetailHeader.
 *
 * On a phone (`compact`) it heads the page instead, a size smaller — as
 * `ProjectIdentity` does.
 */
import type { PartnerDetail } from '~~/layers/partners/types/partner'
import { riskTone, statusTone } from '~~/layers/partners/constants/partner-status'
import { entity } from '~~/layers/shared/theme/tokens'

const props = defineProps<{ partner: PartnerDetail, compact?: boolean }>()

const { formatDate } = useAppFormatters()

/**
 * "Not assessed risk" reads as a kind of risk. It is the absence of an
 * assessment, so it drops the suffix the four real bands share; the words come
 * from the catalogue (`RiskLevel.Unassessed`).
 */
const riskLabel = computed(() =>
  props.partner.riskLevel?.id === 'Unassessed'
    ? props.partner.riskLevel.name
    : `${props.partner.riskLevel?.name} risk`,
)

// `.name`, never the reference: the city is a catalogue row, and a reference
// joined into a string renders `[object Object]`.
const location = computed(() => {
  const city = props.partner.address?.city?.name
  const countries = props.partner.countries.map((c) => c.name).join(', ')
  return [city, countries, props.partner.partnerType?.name].filter(Boolean).join(' · ')
})

// Suspended and Archived are marked states: the avatar desaturates from the
// module colour, the detail's analog of the row-dimming the lists use.
const dormant = computed(() => ['Suspended', 'Archived'].includes(props.partner.status.id))
const avatarClass = computed(() =>
  dormant.value
    ? 'bg-surface-200 text-surface-500 dark:bg-surface-700 dark:text-surface-400'
    : entity.partner,
)

/**
 * Who set the approval, when, and why — read-only, so it rides on the chip as a
 * tooltip. Null when none of the three was recorded, so no empty affordance.
 * `.name`, not the `{ id, name }` reference.
 */
const approvalProvenance = computed(() => {
  const { approvedBy, approvedOnUtc, approvalReason } = props.partner
  const who = [approvedBy?.name, approvedOnUtc ? formatDate(approvedOnUtc) : null]
    .filter(Boolean)
    .join(' · ')
  const lines = [who ? `by ${who}` : null, approvalReason].filter(Boolean)
  return lines.length ? lines.join('\n') : null
})
</script>

<template>
  <div class="flex flex-col gap-3.5">
    <div class="flex items-start gap-3.5">
      <div
        data-test="partner-avatar"
        class="flex shrink-0 items-center justify-center font-bold"
        :class="[avatarClass, compact ? 'size-12 text-xl' : 'size-14 text-[22px]']"
        aria-hidden="true"
      >
        {{ partner.name.charAt(0) }}
      </div>
      <div class="min-w-0">
        <h1 class="font-bold leading-tight text-surface-900 dark:text-surface-50" :class="compact ? 'text-lg' : 'text-xl'">{{ partner.name }}</h1>
        <p class="mt-1 flex items-center gap-1.5 text-[13px] text-surface-500 dark:text-surface-400">
          <UIcon name="i-lucide-map-pin" class="shrink-0 text-xs" />
          <span data-test="partner-location">{{ location || '—' }}</span>
        </p>
      </div>
    </div>
    <div class="flex flex-wrap items-center gap-1.5">
      <AppStatusChip :tone="statusTone(partner.status.id)" :label="partner.status.name" />
      <AppStatusChip v-if="partner.riskLevel" :tone="riskTone(partner.riskLevel.id)" :label="riskLabel" />
      <UTooltip :text="approvalProvenance ?? undefined" :content="{ side: 'bottom' }">
        <span>
          <AppStatusChip
            :tone="partner.approvedForNewProjects ? 'success' : 'neutral'"
            :label="partner.approvedForNewProjects ? 'Approved for new projects' : 'Not approved'"
          />
        </span>
      </UTooltip>
    </div>
  </div>
</template>
