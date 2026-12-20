<script setup lang="ts">
/**
 * One recorded act in the system-wide feed.
 *
 * THE MARKER CARRIES TWO AXES. Its background is the MODULE's colour and its
 * glyph is the ACTION's icon — colour says where, glyph says what. This is the
 * one place the feed departs from the five per-record audit panels, which render
 * the action's semantic TONE instead (red for a revocation, green for an
 * approval).
 *
 * The departure is the point rather than an oversight. A panel sits on a surface
 * that is entirely one module, so the module carries no information there and
 * the marker is free to judge the act. This surface mixes five, and the theme's
 * `entity` palette names exactly that case as its first job: "on a surface
 * mixing modules, the hue says which one". Until this page existed, nothing in
 * the app mixed all of them.
 *
 * The cost, accepted: "this was a revocation" no longer shouts in red. It still
 * reads in the label, and the glyph still differs.
 *
 * THE MODULE IS ALSO WRITTEN OUT, in muted text beside the name. Not redundancy
 * for its own sake — the colour is the fast axis and the word is the one a
 * reader who cannot use hue still gets.
 *
 * READ AS ONE LINE OF A TIMELINE. The clock time sits on the rail at the left
 * (the day heading above carries the date), then the marker, then the record and
 * what happened to it, then who acted, in a column of its own on a wide screen so
 * the page can be scanned by person. A phone folds the time into the top line
 * and the actor under the description.
 *
 * WHO ACTED IS NEVER A GAP. A row written outside a request carries no actor and
 * never will; it reads "Automatic" rather than leaving the column blank.
 *
 * THE SUBJECT LINKS ONLY WHERE THE READER MAY FOLLOW IT. `srm:interactions.read`
 * grants no resource, so somebody can legitimately see that a partner was edited
 * without being entitled to open that partner. A link they cannot follow would
 * make the auditing right look broken, so it is not rendered.
 */
import { activityMarker } from '~~/layers/shared/constants/activity-markers'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'
import { INTERACTION_ENTITY_LABEL, interactionEntityMeta } from '../constants/interaction-entity'
import type { InteractionEntry } from '../types/interaction'

const props = defineProps<{ entry: InteractionEntry }>()

const { humanize } = useAppFormatters()
const { canRead } = useSrmAccess()

/**
 * Resolved through the accessor, never indexed. An entity type this build does
 * not carry degrades to a neutral, unlinked marker — the way `moduleLabel` below
 * falls back to the raw name and `glyph` falls back to a neutral dot. Indexing
 * the table instead answers `undefined`, and both `meta.colour` in the template
 * and the destructure in `to` dereference it inside a render, which the feed has
 * no boundary to contain.
 */
const meta = computed(() => interactionEntityMeta(props.entry.entityType))

const moduleLabel = computed(() => INTERACTION_ENTITY_LABEL[props.entry.entityType] ?? props.entry.entityType)

/** The action's glyph. The tone it also carries is deliberately unused here. */
const glyph = computed(() => activityMarker(props.entry.action).icon)

/**
 * Where the subject's record lives, or null when the reader may not open it,
 * the module has no detail page, or the server could not name the record —
 * there being nothing to point at in the last case.
 */
const to = computed<string | null>(() => {
  if (props.entry.entityName == null) return null
  const { route, resource } = meta.value
  // `resource` is null only for a type this build does not know, which is also a
  // type with no route — checked anyway rather than leaning on that coincidence.
  if (route == null || resource == null || !canRead(resource)) return null
  return route(props.entry.entityId)
})

/** The clock time, local: the day heading above already says which day. */
const time = computed(() =>
  new Date(props.entry.occurredOnUtc).toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' }),
)

const initials = computed(() => {
  const words = props.entry.actor?.name.trim().split(/\s+/) ?? []
  return words.slice(0, 2).map((w) => w[0]?.toUpperCase() ?? '').join('')
})
</script>

<template>
  <article class="grid grid-cols-[2rem_minmax(0,1fr)] items-start gap-x-3 px-4 py-3 md:grid-cols-[3rem_1.75rem_minmax(0,1fr)_12rem] md:gap-x-4">
    <time
      :datetime="entry.occurredOnUtc"
      class="hidden pt-1.5 text-right text-xs tabular-nums text-surface-500 md:block dark:text-surface-400"
    >{{ time }}</time>

    <span
      class="relative z-10 flex size-8 shrink-0 items-center justify-center ring-4 ring-white md:size-7 dark:ring-surface-900"
      :class="meta.colour"
      aria-hidden="true"
    >
      <UIcon :name="glyph" class="size-4 md:size-3.5" />
    </span>

    <div class="flex min-w-0 flex-col gap-0.5">
      <div class="flex items-baseline gap-2.5">
        <span
          data-test="interaction-module"
          class="shrink-0 text-2xs font-semibold uppercase tracking-widest"
          :class="meta.ink"
        >{{ moduleLabel }}</span>

        <span class="ml-auto text-xs tabular-nums text-surface-500 md:hidden dark:text-surface-400">{{ time }}</span>
      </div>

      <NuxtLink
        v-if="to"
        :to="to"
        class="line-clamp-2 text-[15px] font-semibold text-surface-900 hover:underline md:truncate dark:text-surface-50"
      >{{ entry.entityName }}</NuxtLink>
      <span
        v-else-if="entry.entityName"
        class="line-clamp-2 text-[15px] font-semibold text-surface-900 md:truncate dark:text-surface-50"
      >{{ entry.entityName }}</span>
      <!-- The act happened; only its subject cannot be named. Dropping the
           entry would be an audit trail lying by omission, and printing the
           raw identifier is what the partner trail stopped doing. -->
      <span v-else class="text-[15px] font-semibold italic text-surface-400">Record unavailable</span>

      <p class="text-sm text-surface-500 dark:text-surface-400">
        <span class="font-semibold text-surface-700 dark:text-surface-200">{{ humanize(entry.action) }}</span>
        <span class="mx-1.5 text-surface-300 dark:text-surface-600" aria-hidden="true">—</span>
        <span>{{ entry.description }}</span>
      </p>

      <span class="text-xs text-surface-500 md:hidden dark:text-surface-400" :class="{ italic: !entry.actor }">
        {{ entry.actor ? `by ${entry.actor.name}` : 'Automatic' }}
      </span>
    </div>

    <div data-test="interaction-actor" class="hidden min-w-0 items-center gap-2 pt-0.5 md:flex">
      <template v-if="entry.actor">
        <span
          aria-hidden="true"
          class="flex size-6 shrink-0 items-center justify-center bg-primary-50 text-2xs font-semibold text-primary-700 dark:bg-primary-950/40 dark:text-primary-300"
        >{{ initials }}</span>
        <span class="truncate text-sm text-surface-700 dark:text-surface-200">{{ entry.actor.name }}</span>
      </template>
      <span v-else class="text-sm italic text-surface-400">Automatic</span>
    </div>
  </article>
</template>
