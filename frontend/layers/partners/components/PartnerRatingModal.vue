<script setup lang="ts">
/**
 * Rate this partner — every rateable criterion on one sheet, submitted at once.
 *
 * THIS WAS ONE CRITERION PER SUBMISSION, and the argument for that was sound
 * until the endpoint changed. It read: a form covering every criterion at once
 * would be N sequential posts with partial-failure semantics nobody asked for,
 * and each post recomputes the partner's score, so the overall figure would move
 * N times while the user watched. Every clause was true — of N posts. The
 * endpoint now takes `{ ratings: [...] }` in ONE TRANSACTION, so there is no
 * sequence, no partial failure, and the figure moves once. The reasoning was
 * superseded, not mistaken; it is written out here because a reader will find it
 * in the history and needs to know which part stopped applying.
 *
 * RATEABLE CRITERIA ONLY. `isRatable` is true exactly when a POST would be
 * accepted, so a row for anything else is a row that guarantees a refusal.
 * Retired criteria, and criteria of a partner type this partner has left, keep
 * their averages on the panel's breakdown — a figure nobody can add to is
 * history, and history belongs on the record rather than in the form.
 *
 * Listing them disabled with a reason — the way the notifications preferences
 * page handles the SMS channel — does NOT transfer. There, one known channel was
 * missing and hiding it made people hunt. Here the non-rateable set is
 * open-ended: every criterion ever retired, plus every criterion of every type
 * this partner is not. Rendering those would fill the one screen a reviewer
 * opens to work quickly with rows that exist to be refused.
 *
 * PARTIAL SUBMISSION IS THE NORMAL CASE. A row carries no score until it is
 * touched, and only scored rows are sent. A reviewer has an opinion about some
 * criteria and not others; a form demanding all of them would be answered with
 * invented numbers.
 *
 * THE VALIDATION IS LOAD-BEARING NOW. The server discards the WHOLE submission
 * on one invalid entry — including the entries that were fine — so a reviewer
 * who scores eight criteria, writes three comments and forgets one loses all of
 * it. The gate is still the inert submit, but it now has to say WHICH rows are
 * incomplete: at one row "disabled" could only mean one thing, and at eight it
 * refuses without saying where.
 *
 * NO EDIT COUNTERPART. There is no `PUT` on a rating: a correction is a
 * retraction followed by a new rating, which is what keeps an average over the
 * history reproducible.
 */
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import type { CreatePartnerAssessmentRating } from '~~/layers/partners/types/partner-assessment'
import { usePartnerAssessmentStore } from '~~/layers/partners/stores/usePartnerAssessmentStore'
import {
  COMMENT_REQUIRED_AT_OR_BELOW,
  RATING_COMMENT_MAX,
  RATING_MAX,
  RATING_MIN,
} from '~~/layers/partners/types/partner-assessment'

const visible = defineModel<boolean>('visible', { default: false })

/**
 * Recorded, so the partner's stored score moved with it. Emitted rather than
 * refetched here: this sheet knows a write succeeded, and the panel knows what
 * else on the page depends on it.
 */
const emit = defineEmits<{ recorded: [] }>()

const assessment = usePartnerAssessmentStore()
const toast = useAppToast()

const SCORES = Array.from(
  { length: RATING_MAX - RATING_MIN + 1 },
  (_, i) => RATING_MIN + i,
)

/** One row's draft. `score: null` means untouched, and untouched is not sent. */
interface RowDraft {
  score: number | null
  comment: string
}

// A ref rather than a reactive map, so clearing it on open is a reassignment
// instead of a loop of dynamic deletes — which the lint rules refuse, and
// rightly: deleting computed keys one by one is how a stale draft survives.
const drafts = ref<Record<string, RowDraft>>({})

/**
 * The rows, in the order the score endpoint reports them — which is the order
 * the breakdown shows, so the sheet and the card read the same way down.
 */
const rows = computed(() => assessment.ratableCriteria)

function draftFor(id: string): RowDraft {
  drafts.value[id] ??= { score: null, comment: '' }
  return drafts.value[id]!
}

/** A row needs a reason exactly when it has been marked down. */
function commentRequired(id: string): boolean {
  const score = drafts.value[id]?.score
  return score != null && score <= COMMENT_REQUIRED_AT_OR_BELOW
}

function commentMissing(id: string): boolean {
  return commentRequired(id) && !drafts.value[id]?.comment.trim()
}

const scoredIds = computed(() => rows.value
  .map((r) => r.criterion.id)
  .filter((id) => drafts.value[id]?.score != null))

/** Named, not counted: the submit has to say WHERE it is refusing. */
const incompleteIds = computed(() => scoredIds.value.filter(commentMissing))

const incompleteNames = computed(() => rows.value
  .filter((r) => incompleteIds.value.includes(r.criterion.id))
  .map((r) => r.criterion.name))

const canSubmit = computed(() =>
  scoredIds.value.length > 0
  && incompleteIds.value.length === 0
  && !assessment.saving,
)

/**
 * Cleared on every open. A sheet is a session's worth of judgement, and one left
 * over from a partner the reviewer has since navigated away from is worse than
 * an empty one.
 */
function onShow() {
  drafts.value = {}
}

async function onSubmit() {
  if (!canSubmit.value) return

  // Built in ROW ORDER, so an indexed server error — `Ratings[1].Comment` —
  // names something a reader can find. All four documented refusals are
  // preventable here, so this is a net rather than a feature; it costs nothing
  // to keep the order legible.
  const ratings: CreatePartnerAssessmentRating[] = rows.value
    .filter((r) => drafts.value[r.criterion.id]?.score != null)
    .map((r) => ({
      // Reads carry `{ id, name }`, writes carry the bare id. Never the object.
      assessmentCriterionId: r.criterion.id,
      score: drafts.value[r.criterion.id]!.score!,
      // Blank goes as absent, not as an empty string — see the store.
      comment: drafts.value[r.criterion.id]!.comment,
    }))

  const res = await assessment.create(ratings)

  // Keep the whole sheet when the server refuses. Nothing was written, so there
  // is nothing to reconcile — and retyping several comments is the worst thing a
  // failed request can cost.
  if (!res.isSuccess) return

  toast.success(
    ratings.length === 1
      ? 'Assessment recorded'
      : `${ratings.length} assessments recorded`,
  )
  emit('recorded')
  visible.value = false
}
</script>

<template>
  <UModal
    v-model:open="visible"
    title="Assess this partner"
    class="sm:max-w-[44rem]"
    :content="keepOpenOnOutsideClick"
    @enter="onShow"
  >
    <template #body>
      <!-- The catalogue can be long, so the rows scroll and the count rides with
           the submit — the state of the work stays visible without scrolling
           back. -->
      <form class="max-h-[60vh] space-y-3 overflow-y-auto pr-1" @submit.prevent="onSubmit">
        <p class="text-2xs text-surface-400">
          Score what you have a view on. {{ RATING_MIN }} is the weakest,
          {{ RATING_MAX }} the strongest. Every score is kept: this adds to each
          criterion's average rather than replacing it.
        </p>

        <div
          v-for="row in rows"
          :key="row.criterion.id"
          class="border p-3 transition"
          :class="commentMissing(row.criterion.id)
            ? 'border-amber-300 bg-amber-50/40 dark:border-amber-800 dark:bg-amber-950/20'
            : 'border-surface-200 dark:border-surface-700'"
        >
          <div class="flex flex-wrap items-center justify-between gap-3">
            <div class="min-w-0">
              <p class="truncate text-[13px] font-medium text-surface-800 dark:text-surface-200">
                {{ row.criterion.name }}
              </p>
              <!-- The count rides along for the same reason it does on the
                   breakdown: 4.5 from one rating and from twenty are different
                   claims. -->
              <p v-if="row.averageScore != null" class="text-2xs text-surface-400">
                Currently averaging
                <strong class="font-semibold tabular-nums text-surface-600 dark:text-surface-300">
                  {{ row.averageScore.toFixed(2) }}
                </strong>
                over {{ row.ratingCount }}
                {{ row.ratingCount === 1 ? 'assessment' : 'assessments' }}.
              </p>
              <!-- Never a zero: nobody assessed it, which is not the same as a
                   score of nothing. -->
              <p v-else class="text-2xs text-surface-400">Not assessed yet.</p>
            </div>

            <!-- Numerals, not stars. The band is 1–5 integers and the rule that
                 matters — 2 or below needs a comment — is about a number, so the
                 control shows the number the rule speaks about. -->
            <AppSelectButton
              v-model="draftFor(row.criterion.id).score"
              :options="SCORES"
              :aria-label="`Score for ${row.criterion.name}`"
            />
          </div>

          <!-- Appears WITH the rule, not standing empty on every row. A sheet with
               a textarea per criterion is mostly blank space, and the rule only
               ever applies to the rows somebody marked down. -->
          <div v-if="commentRequired(row.criterion.id)" class="mt-3">
            <UTextarea
              v-model="draftFor(row.criterion.id).comment"
              :rows="2"
              autoresize
              class="w-full"
              :maxlength="RATING_COMMENT_MAX"
              :color="commentMissing(row.criterion.id) ? 'error' : undefined"
              :highlight="commentMissing(row.criterion.id)"
              :placeholder="`Why ${draftFor(row.criterion.id).score}? Three e-mails with no reply, deliveries slipping…`"
            />
            <div class="mt-1 flex items-start justify-between gap-3">
              <span class="text-2xs font-medium text-amber-600 dark:text-amber-400">
                A score of {{ COMMENT_REQUIRED_AT_OR_BELOW }} or below needs a comment saying why.
              </span>
              <span class="shrink-0 text-2xs tabular-nums text-surface-400">
                {{ draftFor(row.criterion.id).comment.length }} / {{ RATING_COMMENT_MAX }}
              </span>
            </div>
          </div>
        </div>

        <AppEmptyState
          v-if="!rows.length"
          compact
          icon="i-lucide-inbox"
          title="Nothing to assess"
          subtitle="No criterion is currently assessable for this partner's type."
        />
      </form>
    </template>
    <template #footer>
      <div class="flex w-full items-center justify-between gap-3">
        <!-- The submit refuses; this says where. At one row that was
             unnecessary, and at eight it is the difference between a form that
             explains itself and one that just says no. -->
        <span v-if="incompleteNames.length" class="text-left text-2xs text-amber-600 dark:text-amber-400">
          Needs a comment: {{ incompleteNames.join(', ') }}
        </span>
        <span v-else class="text-2xs tabular-nums text-surface-400">
          {{ scoredIds.length }} of {{ rows.length }} assessed
        </span>

        <div class="flex shrink-0 gap-2">
          <UButton color="neutral" variant="ghost" label="Cancel" @click="visible = false" />
          <UButton
            :label="
              scoredIds.length > 1
                ? `Record ${scoredIds.length} assessments`
                : 'Record assessment'
            "
            icon="i-lucide-check"
            :disabled="!canSubmit"
            :loading="assessment.saving"
            @click="onSubmit"
          />
        </div>
      </div>
    </template>
  </UModal>
</template>
