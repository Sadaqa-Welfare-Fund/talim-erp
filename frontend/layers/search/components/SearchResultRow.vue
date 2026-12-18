<script setup lang="ts">
/**
 * SearchResultRow — one hit on `/search` (Main.dc.html `.row`): the module dot,
 * the code in bold and the title with the query marked, linked to where the
 * record opens; the excerpt for notes and documents; a meta line with the
 * type, the parent record (linked) and the responsible person; on the right the
 * status as a soft badge and how long ago it changed.
 *
 * Status carries no tone: the hit gives a stored name and a display name for
 * seven types' status sets, and judging them here would be a second copy of
 * each module's status colours. Neutral says it "for the record".
 */
import type { SearchHit } from '../types/search'
import { searchEntityMeta } from '../constants/search-entities'
import { searchHitLink } from '../utils/search-links'
import { highlightSegments } from '../utils/highlight'

const props = withDefaults(defineProps<{ hit: SearchHit, q?: string, compact?: boolean }>(), { q: '', compact: false })

const { timeAgo, formatDate } = useAppFormatters()

const meta = computed(() => searchEntityMeta(props.hit.entityType))
const link = computed(() => searchHitLink(props.hit))
const parentLink = computed(() => props.hit.parent ? searchHitLink(props.hit.parent) : null)
const marks = (text: string) => highlightSegments(text, props.q)
</script>

<template>
  <div class="flex items-start gap-3 py-3" :class="compact ? '' : 'sm:gap-4'">
    <span class="mt-1.5 size-2.5 flex-none" :class="meta.dot" :title="meta.label" aria-hidden="true" />
    <div class="min-w-0 flex-1">
      <NuxtLink
        :to="link"
        data-testid="search-row-title"
        class="text-sm font-semibold text-surface-900 hover:text-primary-700 hover:underline dark:text-surface-100 dark:hover:text-primary-300"
      >
        <b v-if="hit.code" class="mr-1.5 font-semibold">{{ hit.code }}</b>
        <template v-for="(seg, i) in marks(hit.title)" :key="i">
          <mark v-if="seg.match" class="bg-primary-100 text-inherit dark:bg-primary-900/60">{{ seg.text }}</mark>
          <template v-else>{{ seg.text }}</template>
        </template>
      </NuxtLink>

      <p
        v-if="hit.excerpt"
        data-testid="search-row-excerpt"
        class="mt-1 max-w-[72ch] text-body text-surface-700 dark:text-surface-300"
        :class="compact ? 'line-clamp-2' : ''"
      >
        <template v-for="(seg, i) in marks(hit.excerpt)" :key="i">
          <mark v-if="seg.match" class="bg-primary-100 text-inherit dark:bg-primary-900/60">{{ seg.text }}</mark>
          <template v-else>{{ seg.text }}</template>
        </template>
      </p>

      <div class="mt-1 flex flex-wrap gap-x-3 gap-y-0.5 text-xs text-surface-500 dark:text-surface-400">
        <span>{{ meta.label }}</span>
        <NuxtLink
          v-if="hit.parent && parentLink"
          :to="parentLink"
          data-testid="search-row-parent"
          class="text-primary-700 hover:underline dark:text-primary-300"
        >
          On {{ hit.parent.name ?? searchEntityMeta(hit.parent.entityType).label }}
        </NuxtLink>
        <span v-if="hit.responsible">{{ hit.responsible.name }}</span>
        <span v-if="compact" class="tabular-nums">{{ timeAgo(hit.updatedOnUtc) }}</span>
      </div>
    </div>

    <div v-if="!compact || hit.statusDisplayName" class="flex flex-none flex-col items-end gap-1 sm:flex-row sm:items-center sm:gap-4">
      <AppStatusChip v-if="hit.statusDisplayName" :label="hit.statusDisplayName" />
      <time
        v-if="!compact"
        :datetime="hit.updatedOnUtc"
        :title="formatDate(hit.updatedOnUtc)"
        class="whitespace-nowrap text-xs tabular-nums text-surface-500 dark:text-surface-400"
      >{{ timeAgo(hit.updatedOnUtc) }}</time>
    </div>
  </div>
</template>
