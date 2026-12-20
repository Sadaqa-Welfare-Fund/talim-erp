<script setup lang="ts">
/**
 * What a partner scores, and everything anyone has recorded about it.
 *
 * THIS REPLACES A STOPGAP, and the file is the same one deliberately. The panel
 * that stood here listed the CRITERIA of the partner's type and said, in as many
 * words, that nothing had been scored — because nothing could be. Ratings, a
 * score and retraction now exist, so the source changes and the panel with it.
 *
 * ONE CALL OPENS IT, and it is a PARTNER call. `GET /assessment-score` returns
 * the criteria together with the figures, behind `srm:partners.read` — so an
 * assessor needs no catalogue grant and THIS SCREEN NEVER CALLS THE CATALOGUE.
 * The store issues a second read for the history, which is a different question.
 *
 * THE CARD IS A SUMMARY AND THE BREAKDOWN FOLDS AWAY. Listing every criterion
 * above the history made the card grow with the CATALOGUE rather than with this
 * partner — a type with a dozen criteria pushed the ratings off the screen, and
 * most of those rows say "not rated". The figure and its coverage are what a
 * reader opens the tab for; the per-criterion averages are what they open next,
 * and they are one click away rather than gone.
 *
 * ONE ENTRY POINT FOR WRITING. The action opens a SHEET listing every rateable
 * criterion with a score control on each — see `PartnerRatingModal`. It used to
 * open a form asking which single criterion was being rated, because the
 * endpoint took one at a time; it now takes a batch in one transaction, so a
 * reviewing session is one submission.
 *
 * A control per criterion row ON THIS PANEL is still refused, and that is a
 * different question: it would put back the length that folding the breakdown
 * took out. The sheet grows with the catalogue behind a click; the card must
 * not.
 *
 * WHAT IT WILL NOT DO:
 *
 *   • Render `PartnerDetail.assessmentScore`. That is the stored projection of
 *     the same figure the endpoint computes live. They must always agree, and
 *     showing both would turn a projection defect into a screen contradicting
 *     itself in place — where the same defect is diagnosed by comparing two
 *     responses.
 *   • Print a 0 for an unrated partner. `null` means unrated; 0 is outside the
 *     1–5 band a rating can carry, so it could only ever be a rendering mistake.
 *   • Invent its own thresholds. The bands live in `scoreTone`, beside the
 *     status and risk tones, so the overall figure, a criterion average and a
 *     single rating in the history cannot disagree about where 3.4 sits.
 *   • Compute anything after a write. Averages are taken over history this
 *     client does not hold; both write paths recompute server-side inside their
 *     own transaction, so the panel refetches.
 */
import { usePartnerAssessmentStore } from '~~/layers/partners/stores/usePartnerAssessmentStore'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { SCORE_TEXT, scoreTone } from '~~/layers/partners/constants/partner-status'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'
import type { CatalogueRef } from '~~/layers/partners/types/partner'
import {
  RATING_MAX,
  type PartnerAssessmentRating,
} from '~~/layers/partners/types/partner-assessment'

const props = defineProps<{
  /**
   * DRIVEN BY THE PARTNER, where the panel it replaces was driven by the type.
   * Everything on screen is resolved from this one id.
   */
  partnerId: string
  /**
   * The partner's type — for COPY ONLY, never for a request. An empty criteria
   * list is a gap in the catalogue rather than in this partner, and saying which
   * type has the gap is the difference between a message someone can act on and
   * one they cannot.
   *
   * Typed as possibly absent though `PartnerDetail` declares it required:
   * `PartnerIdentity` guards it (optional chaining) all the same, so one of the
   * two is wrong. Treating it as absent is the cheaper mistake.
   */
  partnerType?: CatalogueRef | null
}>()

const assessment = usePartnerAssessmentStore()
const partner = usePartnerStore()
const confirm = useAppConfirm()
const toast = useAppToast()
const { canManage } = useSrmAccess()
const { id: myUserId } = useMyAccess()

const canRate = computed(() => canManage('partners'))
const canCurate = computed(() => canManage('catalogues'))

/**
 * Why a rating cannot be recorded right now, or null when it can.
 *
 * TWO CASES, and they are different kinds of thing. An account with no mirrored
 * local user is refused by the server, which resolves the author from the token
 * — so the alternative to this guard is a disabled control traded for a
 * guaranteed 400. Nothing rateable is not a refusal at all: the catalogue has
 * nothing to offer, and the form would open onto an empty picker.
 *
 * NARROWER THAN THE SERVER on the first, knowingly — the same gap `NotesPanel`
 * documents. A caller whose mirror exists but has been DEACTIVATED passes this
 * and is still refused one step further in. Covering that needs `isActive`
 * surfaced from `useMyAccess`, which today returns only the id.
 */
const rateBlockedReason = computed<string | null>(() => {
  if (myUserId.value == null) {
    return 'Your account is not yet linked to a directory user, so assessments cannot be recorded from it'
  }
  if (!assessment.ratableCriteria.length) {
    return 'This partner’s type has no criteria that can still be assessed'
  }
  return null
})

const criteria = computed(() => assessment.score?.criteria ?? [])

/**
 * The overall figure spoken for a screen reader — the same statement the header
 * makes, for the same reason: "3.00" read alone is a number without a scale.
 */
const scoreLabel = computed(() =>
  assessment.score?.overallScore == null
    ? 'Overall score: not assessed'
    : `Overall score: ${assessment.score.overallScore.toFixed(2)} out of ${RATING_MAX}`,
)

/** Two of five is not a figure about five, so the panel says which. */
const coverage = computed(() => ({
  rated: assessment.score?.ratedCriterionCount ?? 0,
  total: criteria.value.length,
}))

/** Folded by default — the summary is what the tab opens for. */
const showBreakdown = ref(false)

const showRating = ref(false)

// ── Criteria, added from the tab ────────────────────────────────────────────
/**
 * A type with no criteria is fixed HERE, not on another screen. The catalogue
 * page opens on every type at once, and its own Add creates a partner TYPE — a
 * curator sent there to give NGO its first criterion had to find NGO in the
 * accordion first. The dialog is the catalogue's own, so the rules match.
 *
 * Name-only, like the catalogue it writes to; the duplicate check has nothing to
 * check against on an empty tab, and the server's skip is reported from the
 * refreshed score instead — see `defineCriteria`.
 */
const CRITERIA_FORM = { label: 'Criteria', shape: 'name', nameMax: 120, nameIsUnique: true } as const
const showAddCriteria = ref(false)

async function addCriteria(payloads: { name: string }[]) {
  const type = props.partnerType
  if (!type) return
  const res = await assessment.defineCriteria(type.id, payloads.map((p) => p.name))
  if (!res.isSuccess) return // useApi surfaced it; the dialog keeps the draft.

  const { added, notAdded } = res.data
  const already = notAdded.length ? `Already under ${type.name}: ${notAdded.join(', ')}` : undefined
  if (!added.length) {
    toast.info(
      notAdded.length === 1 ? `${notAdded[0]} is already under ${type.name}` : `Everything was already under ${type.name}`,
      'It may be retired — restore it in the catalogue.',
    )
    return
  }
  toast.success(added.length === 1 ? 'Criterion added' : `${added.length} criteria added`, already)
  showAddCriteria.value = false
}

onMounted(() => assessment.load(props.partnerId))
onBeforeUnmount(() => assessment.reset())

// ── Retraction ──────────────────────────────────────────────────────────────
/**
 * Only your own. The server answers 403 for anybody else's — deliberately, since
 * the caller can already see the row — so offering the control would produce a
 * refusal they could have been spared.
 *
 * `ratedBy.id` is the LOCAL user id, which is what `useMyAccess` holds, so the
 * comparison needs nothing resolved. NOT `createdBy`: that is the audit column,
 * and it decides nothing.
 */
function isMine(entry: PartnerAssessmentRating): boolean {
  return !!myUserId.value && entry.ratedBy.id === myUserId.value
}

/**
 * A rating was recorded or retracted, so the partner moved with it.
 *
 * `PartnerDetail.assessmentScore` is the STORED PROJECTION of what this tab
 * computes live, recomputed server-side inside the write's own transaction. The
 * assessment endpoints answer with ratings rather than with a partner, so the
 * store behind the header holds whatever it read when the page opened —
 * `assessment.refresh()` moves this tab and nothing above it. The header's
 * figure then disagrees with the tab's, on the same screen, and the reader has
 * no way to tell which one is stale.
 *
 * `refreshCurrent`, NOT `fetchOne`: the latter blanks `current` before reading,
 * which is right for a navigation and would unmount this tab strip mid-action.
 *
 * ONE PLACE, because there are two ways in — the sheet records, this panel
 * retracts — and the second is exactly the one a narrower fix forgets.
 *
 * Not awaited by the caller: the toast has already fired and the figure it
 * corrects is two folds above. Nothing here waits on the network.
 */
function onScoreMoved() {
  void partner.refreshCurrent()
}

function askRetract(entry: PartnerAssessmentRating) {
  confirm.require({
    header: 'Retract assessment',
    message:
      'This assessment leaves every view and stops counting toward the score. Assessments cannot be edited, so this cannot be undone — record a new one to replace it.',
    acceptLabel: 'Retract',
    rejectLabel: 'Cancel',
    acceptProps: { severity: 'danger', size: 'small' },
    rejectProps: { severity: 'secondary', text: true, size: 'small' },
    accept: async () => {
      const res = await assessment.retract(entry.id)
      if (!res.isSuccess) return
      toast.success('Assessment retracted')
      onScoreMoved()
    },
  })
}
</script>

<template>
  <div class="space-y-4">
    <AppCard>
      <div v-if="assessment.loading" class="space-y-3">
        <USkeleton class="h-12" />
        <USkeleton class="h-5 w-48" />
      </div>

      <!-- No type AND nothing recorded: there is nothing to assess against, and
           the fix is on the profile. A partner that has LEFT a type still has
           history, which is why this is not a guard on the request. -->
      <AppEmptyState
        v-else-if="!partnerType && !criteria.length"
        compact
        icon="i-lucide-building-2"
        title="This partner has no type"
        subtitle="Assessment criteria come from the partner's type. Set one on the profile and its criteria appear here."
      />

      <!-- A type with no criteria is a gap in the CATALOGUE, not in this
           partner — so the way out points at the catalogue, for whoever may
           curate it, and is absent for whoever may not. -->
      <AppEmptyState
        v-else-if="!criteria.length"
        compact
        icon="i-lucide-list-checks"
        :title="`No criteria for ${partnerType?.name} yet`"
        subtitle="Criteria are defined per partner type. Once they exist, every partner of this type is assessed on them."
      >
        <!-- Added here, on the tab; the catalogue stays one click away for
             renaming and retiring, which this tab does not do. -->
        <template v-if="canCurate" #action>
          <div class="flex flex-wrap items-center gap-2">
            <UButton
              label="Add Criteria"
              icon="i-lucide-plus"
              @click="showAddCriteria = true"
            />
            <UButton
              label="Manage in Catalogue"
              trailing-icon="i-lucide-arrow-right"
              color="neutral"
              variant="ghost"
              @click="navigateTo('/system-settings/catalogues/partnerType')"
            />
          </div>
        </template>
      </AppEmptyState>

      <template v-else>
        <!-- THE SUMMARY. One figure, what it rests on, and the way to add to
             it. Nothing here grows with the catalogue. -->
        <div class="flex flex-wrap items-start justify-between gap-4">
          <div class="min-w-0">
            <h3 class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">
              Overall score
            </h3>

            <!-- SAME TREATMENT AS THE DETAIL HEADER, deliberately: it is the same
                 number, and the two live one click apart. Figure in the ink
                 colour, ceiling in the muted one, `RATING_MAX` supplying the 5
                 so neither place can drift from the bound the form enforces.

                 The denominator earns its place here for the same reason it
                 does up there — 3.00 means nothing until the scale is known —
                 even though this panel also spells out the coverage below.

                 null is NOT zero and does not render as one. -->
            <p
              v-if="assessment.score?.overallScore != null"
              class="mt-1.5 flex items-baseline gap-1"
              :aria-label="scoreLabel"
            >
              <span
                class="text-3xl font-bold leading-none tabular-nums"
                :class="SCORE_TEXT[scoreTone(assessment.score.overallScore)]"
              >
                {{ assessment.score.overallScore.toFixed(2) }}
              </span>
              <span class="text-sm font-medium text-surface-400">/ {{ RATING_MAX }}</span>
            </p>
            <p v-else class="mt-1.5 text-[15px] font-medium text-surface-400" :aria-label="scoreLabel">
              Not assessed
            </p>

            <p class="mt-2 text-[11.5px] leading-snug text-surface-500 dark:text-surface-400">
              <template v-if="coverage.rated">
                Averaged over {{ coverage.rated }} of {{ coverage.total }}
                {{ coverage.total === 1 ? 'criterion' : 'criteria' }},
                from {{ assessment.totalCount }}
                {{ assessment.totalCount === 1 ? 'assessment' : 'assessments' }}.
                Each criterion weighs the same, however often it has been assessed.
              </template>
              <template v-else>
                {{ coverage.total }} {{ coverage.total === 1 ? 'criterion' : 'criteria' }} defined,
                none assessed yet.
              </template>
            </p>
          </div>

          <UTooltip v-if="canRate" :text="rateBlockedReason ?? undefined" :content="{ side: 'top' }">
            <UButton
              label="New Assessment"
              icon="i-lucide-plus"
              :disabled="!!rateBlockedReason"
              @click="showRating = true"
            />
          </UTooltip>
        </div>

        <!-- The per-criterion averages, one click away rather than always on.
             Every average still travels with its rating count — folding changes
             when they are read, not whether. -->
        <div class="mt-4 border-t border-surface-100 pt-3 dark:border-surface-700">
          <button
            type="button"
            class="flex w-full items-center gap-1.5 text-xs font-medium text-surface-500 transition hover:text-surface-700 dark:text-surface-400 dark:hover:text-surface-200"
            :aria-expanded="showBreakdown"
            @click="showBreakdown = !showBreakdown"
          >
            <UIcon
              :name="showBreakdown ? 'i-lucide-chevron-down' : 'i-lucide-chevron-right'"
              class="text-[10px]"
            />
            {{ showBreakdown ? 'Hide' : 'Show' }} breakdown
            <span class="text-surface-400">
              ({{ coverage.total }} {{ coverage.total === 1 ? 'criterion' : 'criteria' }})
            </span>
          </button>

          <!-- `row`, not `criterion`: every field beside `row.criterion`
               describes this PARTNER'S STANDING on it, not the catalogue row. -->
          <ul v-if="showBreakdown" class="mt-1 divide-y divide-surface-100 dark:divide-surface-700">
            <li
              v-for="row in criteria"
              :key="row.criterion.id"
              class="flex items-center gap-3 py-2.5"
            >
              <div class="min-w-0 flex-1">
                <p class="truncate text-[13px] text-surface-700 dark:text-surface-200">
                  {{ row.criterion.name }}
                </p>
                <!-- A criterion stops being assessable when it is retired OR
                     when it belongs to a type this partner has left. The
                     response carries no reason and this says none — guessing
                     would be wrong for the second case. Its assessments still
                     count either way, which is the part worth stating. -->
                <p v-if="!row.isRatable" class="mt-0.5 text-2xs text-surface-400">
                  No longer assessed — earlier assessments still count
                </p>
              </div>

              <div class="shrink-0 text-right">
                <template v-if="row.averageScore != null">
                  <!-- Same bands as the overall above it. A breakdown whose
                       rows stayed neutral under a toned total would read as a
                       rendering slip rather than a hierarchy. -->
                  <span
                    class="text-[13px] font-semibold tabular-nums"
                    :class="SCORE_TEXT[scoreTone(row.averageScore)]"
                  >
                    {{ row.averageScore.toFixed(2) }}
                  </span>
                  <!-- The count never travels apart from the average: 4.5 from
                       one rating and 4.5 from twenty are different claims. -->
                  <span class="ml-1.5 text-2xs tabular-nums text-surface-400">
                    {{ row.ratingCount }}
                    {{ row.ratingCount === 1 ? 'assessment' : 'assessments' }}
                  </span>
                </template>
                <span v-else class="text-2xs text-surface-400">Not assessed</span>
              </div>
            </li>
          </ul>
        </div>
      </template>
    </AppCard>

    <CatalogueRowModal
      v-if="canCurate && partnerType"
      v-model:visible="showAddCriteria"
      :catalogue="CRITERIA_FORM"
      :title="`Add criteria to ${partnerType.name}`"
      :saving="assessment.saving"
      @submit="addCriteria"
    />

    <PartnerRatingModal v-if="canRate && myUserId" v-model:visible="showRating" @recorded="onScoreMoved" />

    <!-- ── History ──────────────────────────────────────────────────────────
         Every rating, not only the ones carrying a comment: a score given
         without one is a complete record and it counts toward the average, and
         the API has no filter for "has a comment" — so a client-side one would
         leave this list and its total describing different sets. -->
    <AppCard v-if="criteria.length">
      <div class="mb-2 flex flex-wrap items-center justify-between gap-3">
        <p class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">
          {{ assessment.totalCount }}
          {{ assessment.totalCount === 1 ? 'assessment' : 'assessments' }} recorded
        </p>
      </div>

      <div
        v-if="assessment.ratingsLoading && !assessment.ratings.length"
        class="flex justify-center py-12"
      >
        <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
      </div>

      <AppEmptyState
        v-else-if="!assessment.ratings.length"
        compact
        icon="i-lucide-star"
        title="Nothing recorded yet"
        subtitle="Assess a criterion and the judgement appears here, with who made it and when."
      />

      <div v-else>
        <ol>
          <li v-for="(entry, i) in assessment.ratings" :key="entry.id">
            <USeparator v-if="i > 0" class="!my-0" />
            <!-- The row renders from the rating alone: the criterion and the
                 author both arrive named, so nothing is joined here. -->
            <PartnerRatingEntry
              :rating="entry"
              :can-retract="canRate && isMine(entry)"
              @retract="askRetract"
            />
          </li>
        </ol>

        <AppPaginator
          :rows="assessment.pageSize"
          :total-records="assessment.totalCount"
          :page-number="assessment.pageNumber"
          @page="assessment.setPage($event)"
        />
      </div>
    </AppCard>
  </div>
</template>
