<script setup lang="ts">
/**
 * ProjectDeliveredBy — the partner and the campaign that deliver the project,
 * as LINKS. They used to have a tab each, holding one name and one button; a
 * tab that holds a link is a link. Sits in the desktop rail under the
 * lifecycle, and again in the Overview tab.
 */
import type { ProjectDetail } from '~~/layers/projects/types/project'
import { entity } from '~~/layers/shared/theme/tokens'

defineProps<{ project: ProjectDetail }>()

// Rendered twice on a desktop (rail and Overview), so the heading id is per instance.
const headingId = useId()
const label = 'text-2xs font-semibold uppercase tracking-wide text-surface-400'
const link = 'group flex items-center gap-3 py-2 text-[13px] hover:bg-surface-50 focus-visible:outline-2 focus-visible:outline-primary-600 dark:hover:bg-surface-700/40'
</script>

<template>
  <section :aria-labelledby="headingId">
    <h3 :id="headingId" :class="label">Delivered by</h3>
    <div data-test="project-delivered-by" class="mt-1 flex flex-col">
      <NuxtLink :to="`/partners/${project.partner.id}`" :class="link">
        <span class="flex size-8 shrink-0 items-center justify-center" :class="entity.partner" aria-hidden="true">
          <UIcon name="i-lucide-building-2" />
        </span>
        <span class="flex min-w-0 flex-1 flex-col">
          <span class="text-2xs text-surface-500 dark:text-surface-400">Partner</span>
          <span class="truncate font-semibold text-surface-800 dark:text-surface-100">{{ project.partner.name }}</span>
        </span>
        <UIcon name="i-lucide-chevron-right" class="shrink-0 text-surface-400" aria-hidden="true" />
      </NuxtLink>
      <NuxtLink v-if="project.campaign" :to="`/campaigns/${project.campaign.id}`" :class="link">
        <span class="flex size-8 shrink-0 items-center justify-center" :class="entity.campaign" aria-hidden="true">
          <UIcon name="i-lucide-megaphone" />
        </span>
        <span class="flex min-w-0 flex-1 flex-col">
          <span class="text-2xs text-surface-500 dark:text-surface-400">Campaign</span>
          <span class="truncate font-semibold text-surface-800 dark:text-surface-100">{{ project.campaign.name }}</span>
        </span>
        <UIcon name="i-lucide-chevron-right" class="shrink-0 text-surface-400" aria-hidden="true" />
      </NuxtLink>
      <p v-else class="py-2 text-[13px] text-surface-400 dark:text-surface-500">No campaign linked</p>
    </div>
  </section>
</template>
