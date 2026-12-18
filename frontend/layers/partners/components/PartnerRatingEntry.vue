<script setup lang="ts">
/**
 * One recorded rating, as it appears in a partner's assessment history.
 *
 * EVERY RATING IS A ROW, not only the ones carrying a comment. A 5 with nothing
 * written is a judgement somebody recorded and it counts toward the average; the
 * API offers no "has comment" filter, so hiding those rows would mean filtering
 * a paged response on the client and leaving the visible list and its total
 * count describing different sets.
 *
 * IT RENDERS FROM THE RATING ALONE. The criterion and the author both arrive
 * named, so nothing is joined, passed in or looked up. This row once took the
 * criterion's name as a prop because the rating carried a bare id — worth
 * remembering only because it is why the row has no other dependencies.
 *
 * Row shape follows `NoteEntry`: marker left, primary line beside it, content
 * beneath, and the caller supplies the divider between entries. Not a timeline —
 * a connector would assert that one rating led to the next, where these are
 * independent judgements that happen to be ordered by time.
 */
import { SCORE_MARKER, scoreTone } from '~~/layers/partners/constants/partner-status'
import type { PartnerAssessmentRating } from '~~/layers/partners/types/partner-assessment'

const props = withDefaults(
  defineProps<{
    rating: PartnerAssessmentRating
    /** Whether the caller may retract this one — the owning surface decides. */
    canRetract?: boolean
  }>(),
  { canRetract: false },
)

const emit = defineEmits<{ retract: [rating: PartnerAssessmentRating] }>()

const { formatDateTime, timeAgo, initials } = useAppFormatters()

const DAY_MS = 24 * 60 * 60 * 1000

/**
 * Within a day "3h ago" reads better than a timestamp; past that the date is
 * what makes an entry findable. Both formatters already exist.
 */
const recordedAt = computed(() => {
  const iso = props.rating.createdOnUtc
  return Date.now() - new Date(iso).getTime() < DAY_MS ? timeAgo(iso) : formatDateTime(iso)
})

/**
 * Who recorded it, resolved server-side.
 *
 * DEGRADES TO THE IDENTIFIER when the local user mirror has never seen the user,
 * and is rendered as it comes — there is nothing better to put there. NOTHING
 * HERE RESOLVES A NAME: an assessor holds partner permissions and may hold no
 * grant to read users at all, so a client-side lookup would fail for exactly the
 * callers this tab is for.
 */
const author = computed(() => props.rating.ratedBy.name)

/**
 * Tone by score, from the shared bands.
 *
 * THIS ROW USED TO OWN THE THRESHOLDS and no longer does. They moved to
 * `scoreTone`, beside the status and risk tones, the moment the overall figure
 * and the criterion averages needed the same bands — a second table here would
 * have been the copy that eventually disagreed about 3.5.
 *
 * Ordered, not categorical: unlike an owner kind, 1 and 5 are not two equivalent
 * labels. The numeral is always shown and always means itself; the fill only
 * stops a wall of history rows reading as undifferentiated.
 */
const tone = computed(() => SCORE_MARKER[scoreTone(props.rating.score)])
</script>

<template>
  <div class="flex items-start gap-2.5 py-4">
    <!-- The score itself as the marker, sized as `NoteEntry` sizes its avatar.
         An initials circle would need a name this row may not have. -->
    <div
      class="flex h-7 w-7 shrink-0 items-center justify-center rounded-full ledger-round text-xs font-bold tabular-nums"
      :class="tone"
    >
      {{ rating.score }}
    </div>

    <div class="min-w-0 flex-1">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <p class="min-w-0 text-[13px] font-semibold text-surface-800 dark:text-surface-200">
          <span class="truncate">{{ rating.criterion.name }}</span>
          <span class="ml-1 text-2xs font-normal tabular-nums text-surface-400">
            {{ recordedAt }}
          </span>
        </p>

        <div class="flex shrink-0 items-center gap-2">
          <span class="flex items-center gap-1.5 text-2xs text-surface-500 dark:text-surface-400">
            <span
              class="flex h-4 w-4 items-center justify-center rounded-full ledger-round bg-primary-500/10 text-[8px] font-bold text-primary-600 dark:text-primary-400"
            >
              {{ initials(author) }}
            </span>
            {{ author }}
          </span>

          <!-- Only your own: the server refuses anyone else's with a 403, so
               offering it would produce a refusal you could be spared. The
               rating itself stays readable either way.

               NO EDIT BESIDE IT, and there is none to offer — the API has no
               PUT on a rating. -->
          <UTooltip v-if="canRetract" text="Retract" :content="{ side: 'top' }">
            <UButton
              icon="i-lucide-trash-2"
              color="error"
              variant="ghost"
              square
              aria-label="Retract Assessment"
              @click="emit('retract', rating)"
            />
          </UTooltip>
        </div>
      </div>

      <!-- Absent on most rows above a 2, and its absence is not a gap: a score
           given without comment is a complete record. Nothing stands in for it. -->
      <p
        v-if="rating.comment"
        class="mt-0.5 max-w-prose whitespace-pre-line text-[13px] leading-relaxed text-surface-600 dark:text-surface-400"
      >
        {{ rating.comment }}
      </p>
    </div>
  </div>
</template>
