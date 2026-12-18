<script setup lang="ts">
/**
 * The feed's entries, grouped under the day they occurred on.
 *
 * WHY GROUP AT ALL. The five per-record panels cover one record's lifetime at
 * five rows a page and never needed this. A global feed crosses weeks at twenty,
 * and the day is the boundary a reader actually navigates by — "what happened
 * today" is the question, and answering it should not require reading twenty
 * timestamps. It is the one structural device here that encodes something true
 * about the content rather than decorating it.
 *
 * PRESENTATIONAL ONLY. Paging is offset-based over a merged stream, so a day can
 * straddle a page boundary and its heading simply appears again on the next
 * page. Regrouping to keep days whole would mean variable page sizes and a total
 * that no longer matches the paging control — a real cost to avoid a repeated
 * heading, which is the honest artefact of offset paging.
 *
 * GROUPED BY LOCAL DAY, not by the UTC date in the timestamp. The reader's
 * "today" is theirs, and a feed that put this morning's activity under yesterday
 * for anyone east of UTC would be wrong in the way nobody reports because it
 * looks like the data.
 */
import type { InteractionEntry } from '../types/interaction'

const props = defineProps<{ entries: InteractionEntry[] }>()

const { formatDate } = useAppFormatters()

/** Local-day key, so grouping and labelling agree on where a day starts. */
function dayKey(iso: string): string {
  const d = new Date(iso)
  return `${d.getFullYear()}-${d.getMonth()}-${d.getDate()}`
}

function dayLabel(iso: string): string {
  const d = new Date(iso)
  const today = new Date()
  const yesterday = new Date()
  yesterday.setDate(today.getDate() - 1)

  if (dayKey(iso) === dayKey(today.toISOString())) return 'Today'
  if (dayKey(iso) === dayKey(yesterday.toISOString())) return 'Yesterday'
  return formatDate(d)
}

/** "Tuesday 1 December": the heading says when relative to now, this says which day. */
function fullDate(iso: string): string {
  return new Date(iso).toLocaleDateString('en-GB', { weekday: 'long', day: 'numeric', month: 'long' })
}

/**
 * The page's entries in order, cut into day runs.
 *
 * A RUN, not a bucket. The server returns the page already sorted newest-first,
 * so consecutive entries sharing a day are one group and the order is preserved
 * by construction. Bucketing into a map keyed by day would have to re-sort both
 * the groups and their contents, and would silently repair an ordering bug on
 * the server instead of showing it.
 */
const groups = computed(() => {
  const out: { id: string, key: string, label: string, date: string, entries: InteractionEntry[] }[] = []

  for (const entry of props.entries) {
    const key = dayKey(entry.occurredOnUtc)
    const current = out.at(-1)

    if (current?.key === key) {
      current.entries.push(entry)
      continue
    }

    // `key` compares runs; `id` renders them, and they are not the same thing.
    // Two runs of one day share a `key` by design — that is the out-of-order
    // response this grouping shows rather than repairs — so keying the template
    // on the day would hand Vue two siblings under one identity. The entry that
    // opened the run is unique, and taking it here rather than reading
    // `entries[0]` in the template keeps that a property of the data.
    out.push({ id: entry.id, key, label: dayLabel(entry.occurredOnUtc), date: fullDate(entry.occurredOnUtc), entries: [entry] })
  }

  return out
})
</script>

<template>
  <div>
    <!-- `group.id`, never `group.key`: the day is what runs are compared by, and
         two runs of one day share it on purpose. See the grouping above. -->
    <section v-for="group in groups" :key="group.id" :aria-label="group.date">
      <header class="flex items-baseline gap-3 border-t border-surface-100 bg-surface-50/70 px-4 pb-2 pt-3.5 first:border-t-0 dark:border-surface-800 dark:bg-surface-900/40">
        <h3 class="font-display text-xl font-bold leading-none text-surface-900 dark:text-surface-50">{{ group.label }}</h3>
        <span data-test="interaction-day-date" class="text-2xs font-semibold uppercase tracking-widest text-surface-400">{{ group.date }}</span>
        <span class="h-px flex-1 self-center bg-surface-200 dark:bg-surface-700" aria-hidden="true" />
        <span class="text-xs tabular-nums text-surface-500 dark:text-surface-400">
          {{ group.entries.length }} {{ group.entries.length === 1 ? 'action' : 'actions' }}
        </span>
      </header>

      <!-- The time rail: one line down the markers' centre, so a day reads as a
           timeline. On a phone the marker leads the row; on a wide screen the
           clock time sits to its left. -->
      <div class="relative">
        <span class="absolute inset-y-0 left-8 w-px bg-surface-200 md:left-[5.875rem] dark:bg-surface-700" aria-hidden="true" />
        <InteractionEntry v-for="entry in group.entries" :key="entry.id" :entry="entry" />
      </div>
    </section>
  </div>
</template>
