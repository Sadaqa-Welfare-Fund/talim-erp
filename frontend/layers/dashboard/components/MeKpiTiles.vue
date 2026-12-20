<script setup lang="ts">
/**
 * MeKpiTiles — the signed-in user's three headline counts: open tasks, active
 * projects, active campaigns.
 *
 * The icon carries the MODULE's own colour (the `entity` palette — task violet,
 * project orange, campaign fuchsia), the same categorical identity the sidebar
 * and chips use, so a glance ties each count to its module. Attention
 * (overdue tasks, delayed projects/campaigns) is read from `MeAttentionBand`
 * and the overdue card, not coloured into these tiles.
 */
import type { MeOverview } from '~~/layers/shared/types/me-overview'
import { entity } from '~~/layers/shared/theme/tokens'

const props = defineProps<{ overview: MeOverview }>()

const tiles = computed(() => [
  {
    label: 'Open tasks',
    value: props.overview.tasks.open,
    icon: 'i-lucide-square-check',
    accent: entity.task,
  },
  {
    label: 'Active projects',
    value: props.overview.projects.active,
    icon: 'i-lucide-briefcase',
    accent: entity.project,
  },
  {
    label: 'Active campaigns',
    value: props.overview.campaigns.active,
    icon: 'i-lucide-megaphone',
    accent: entity.campaign,
  },
])
</script>

<template>
  <div class="grid grid-cols-1 gap-3 sm:grid-cols-3">
    <AppStatCard
      v-for="t in tiles"
      :key="t.label"
      :label="t.label"
      :value="t.value"
      :icon="t.icon"
      :accent="t.accent"
      variant="vertical"
    />
  </div>
</template>
