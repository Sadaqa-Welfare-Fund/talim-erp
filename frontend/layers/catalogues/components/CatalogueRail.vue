<script setup lang="ts">
/**
 * CatalogueRail — the catalogue list, in two groups.
 *
 * THE SPLIT IS THE ONE STRUCTURAL DECISION ON THIS SCREEN, and it is not
 * grouping for tidiness. Eleven of the twenty-two catalogues are database tables
 * with add, rename and retire behind them. Eleven are SmartEnums compiled into
 * the backend, with NO admin endpoint at all.
 *
 * Listed together they promise an edit that cannot happen, and someone discovers
 * the truth by finding no button — which teaches nothing. Listed as one group of
 * eleven, an administrator hunting for "task status" finds nothing and concludes
 * the screen is unfinished.
 *
 * Split, the rail answers before it is asked: the catalogue is there, in the
 * lower group, under a heading that says why.
 *
 * Both groups come from the registry, so the rail cannot drift from what the
 * routes actually support.
 */
import { CURATED_CATALOGUES, CODE_CATALOGUES } from '~~/layers/catalogues/constants/catalogue-registry'

defineProps<{ selected: string }>()
</script>

<template>
  <nav class="flex flex-col gap-5">
    <div>
      <p class="px-3 pb-1.5 text-[10.5px] font-semibold uppercase tracking-wider text-surface-400">
        Curated
      </p>
      <NuxtLink
        v-for="c in CURATED_CATALOGUES"
        :key="c.key"
        :to="`/system-settings/catalogues/${c.key}`"
        class="group mb-0.5 flex items-center gap-2.5 px-3 py-2 text-[13px] transition"
        :class="selected === c.key
          ? 'bg-primary-50 font-semibold text-primary-700 dark:bg-surface-700 dark:text-white'
          : 'text-surface-600 hover:bg-surface-100 hover:text-surface-900 dark:text-surface-300 dark:hover:bg-surface-700 dark:hover:text-white'"
      >
        <UIcon :name="c.icon" class="text-[13px]" />
        <span class="truncate">{{ c.label }}</span>
      </NuxtLink>

    </div>

    <div>
      <!-- The heading carries the reason, so it is read once for eleven
           catalogues rather than discovered eleven times. -->
      <p class="px-3 pb-1.5 text-[10.5px] font-semibold uppercase tracking-wider text-surface-400">
        Defined in code
      </p>
      <NuxtLink
        v-for="c in CODE_CATALOGUES"
        :key="c.key"
        :to="`/system-settings/catalogues/${c.key}`"
        class="group mb-0.5 flex items-center gap-2.5 px-3 py-2 text-[13px] transition"
        :class="selected === c.key
          ? 'bg-surface-100 font-semibold text-surface-800 dark:bg-surface-700 dark:text-white'
          : 'text-surface-500 hover:bg-surface-100 hover:text-surface-800 dark:text-surface-400 dark:hover:bg-surface-700 dark:hover:text-white'"
      >
        <UIcon :name="c.icon" class="text-[13px]" />
        <span class="truncate">{{ c.label }}</span>
        <UIcon name="i-lucide-lock" class="ml-auto shrink-0 text-[10px] text-surface-400" />
      </NuxtLink>
    </div>
  </nav>
</template>
