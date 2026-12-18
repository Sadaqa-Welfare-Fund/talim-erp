<script setup lang="ts">
/**
 * PartnerCompliancePanel — the compliance record, and the two governance acts
 * that sit beside it.
 *
 * ONE CARD PER ENDPOINT. Everything `PUT /api/partners/{id}/compliance` owns —
 * due diligence, risk, red flags, the programme-area judgements, the
 * recommendation — lives in a single card, and the button that edits them lives
 * on that card. Approval and the MoU have their own endpoints, so they have
 * their own cards and their own controls.
 *
 * THAT BOUNDARY REPLACED A SENTENCE. An earlier layout spread the five fields
 * across three labelled bands with one edit button floating above them all, and
 * needed a note reading "each is recorded on its own" to explain why that button
 * did not touch approval or the MoU. The card's edge now says it: what the
 * button edits is what the box contains.
 *
 * ONE GRAMMAR INSIDE THE CARD: `label · value`, an em dash where nothing was
 * recorded. Five fields of three different natures — enums, lists, prose — read
 * as one record rather than as three widgets sharing a border.
 *
 * FOUR ZONES, RULED, IN THE ORDER THAT ARGUES:
 *
 *     positions        where the vetting reached, and how risky we judge it
 *     concerns         what has been raised against the partner
 *     fit              the areas we would trust it in
 *     the sentence     why, in somebody's own words
 *
 * Read top to bottom, a partner not yet vetted, judged High risk, carrying
 * three flags, recommended for three programme areas anyway, says that plainly.
 * The order was carried by four band LABELS while this was seven cards; at
 * three cards adjacency does it again, and the sequence moved inside.
 *
 * RED FLAGS WEAR CHIPS AND THE JUDGEMENTS DO NOT. Four stacked lists would make
 * "Red flags" read as a fourth judgement role, and it is a different noun — a
 * concern about the partner, not an area to work in. The chip/text contrast
 * separates those two zones better than the rule between them does.
 *
 * `PartnerDecisionSummary` renders the judgements and the recommendation above
 * the tab strip as colour-coded chip clouds. That overlap is deliberate: the
 * summary is a VERDICT read at a glance and may be incomplete, this is the
 * RECORD and shows every field the editor writes — including the roles nobody
 * filled, which a chip cloud turns into a grey "None" that dissolves.
 *
 * NO NEW READS. Everything renders off the `PartnerDetail` the page already
 * holds, and every write here returns the partner and is adopted whole.
 */
import type { PartnerDetail, ProgramAreaJudgement } from '~~/layers/partners/types/partner'
import type { UserRef } from '~~/layers/identity/types/access'
import { riskTone } from '~~/layers/partners/constants/partner-status'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ partner: PartnerDetail }>()

const { formatDate } = useAppFormatters()
const { hasPermission } = useMyAccess()

const canManage = computed(() => hasPermission(srmPerm('partners', 'manage')))
const editing = ref(false)

/** A date the backend may have left unset as `0001-01-01`. */
function realDate(iso: string | null): string | null {
  if (!iso) return null
  const d = new Date(iso)
  return d.getFullYear() > 1 ? formatDate(iso) : null
}

/**
 * Who and when, as one line. Null when the record names neither.
 *
 * `.name`, never the reference: `approvedBy` and `mouSignedBy` are `{ id, name }`
 * and a reference interpolated into a string reads `[object Object]` — which is
 * what the detail header's tooltip did before these were typed correctly.
 */
function signature(by: UserRef | null, on: string | null): string | null {
  return [by?.name, realDate(on)].filter(Boolean).join(' · ') || null
}

/**
 * The three judgement roles, ALWAYS ALL THREE — an empty one included.
 *
 * A role left empty is a field nobody filled, and on a record that is
 * information: without the empty rows a reader cannot tell an unjudged partner
 * from one judged safe everywhere. The ROLE carries the tone; the programme-area
 * names stay in the body colour and read as a list, which is what they are.
 */
const ROLES = [
  { role: 'RecommendedFor', label: 'Recommended', tone: 'text-emerald-600 dark:text-emerald-400' },
  { role: 'CautionFor', label: 'Use caution', tone: 'text-amber-600 dark:text-amber-400' },
  { role: 'AvoidFor', label: 'Avoid', tone: 'text-rose-600 dark:text-rose-400' },
] as const

const judgements = computed(() =>
  ROLES.map((r) => ({
    ...r,
    areas: props.partner.programAreaJudgements
      .filter((j: ProgramAreaJudgement) => j.role === r.role)
      .map((j) => j.name)
      .join(' · '),
  })),
)

const approval = computed(() => ({
  fact: props.partner.approvedForNewProjects
    ? 'Approved for new projects'
    : 'Not approved for new projects',
  tone: props.partner.approvedForNewProjects
    ? 'text-emerald-600 dark:text-emerald-400'
    : TODO_FACT,
  signature: signature(props.partner.approvedBy, props.partner.approvedOnUtc),
  reason: props.partner.approvalReason?.trim() || null,
}))

/**
 * OPEN ITEMS. The Compliance tab's badge counts these two, so each card that
 * holds one says so, in the same place, and says what closing it takes. They
 * are read one by one because they are not the same kind of act:
 *
 *   Approval  GATES new projects and flips back on a second click. The note
 *             names what approving unlocks, and flags unfinished due diligence
 *             — the vetting the decision should rest on — when there is some.
 *   MoU       gates nothing in this app, and CANNOT be undone. The note says
 *             when to record it and that it is stamped with today's date,
 *             since the client cannot send another.
 *
 * A reader without `partners.manage` sees no button, so the note points at who
 * can act instead of describing a control they do not have.
 */
const approvalTodo = computed<string | null>(() => {
  if (props.partner.approvedForNewProjects) return null
  if (!canManage.value) return 'A partner manager has to approve it before it can be used on new projects.'
  const dd = props.partner.dueDiligenceStatus
  const vetting = dd && dd.id !== 'Approved' ? ` Due diligence is ${dd.name}.` : ''
  return `Approve this partner to make it available on new projects.${vetting}`
})

const mouTodo = computed<string | null>(() => {
  if (props.partner.mouSigned) return null
  if (!canManage.value) return 'A partner manager records it once the memorandum is signed.'
  return "Mark it signed once the signed memorandum is in hand. It's recorded with today's date and can't be undone."
})

/** The open-item edge: the stat cards' top rule, in the attention tone. */
const TODO_CARD = 'border-t-2 border-t-amber-400 dark:border-t-amber-500'
const TODO_FACT = 'text-amber-700 dark:text-amber-300'

const mou = computed(() => ({
  fact: props.partner.mouSigned ? 'Signed' : 'Not signed',
  tone: props.partner.mouSigned
    ? 'text-emerald-600 dark:text-emerald-400'
    : TODO_FACT,
  signature: signature(props.partner.mouSignedBy, props.partner.mouSignedOnUtc),
}))
</script>

<template>
  <div class="space-y-4">
    <!-- ── THE COMPLIANCE RECORD ─────────────────────────────────────────
         One card, one endpoint, one button. Unlabelled: the tab already names
         it, and "Edit compliance" in its corner names it again. -->
    <AppCard padding="sm">
      <div v-if="canManage" class="mb-4 flex justify-end">
        <UButton
          color="neutral"
          variant="outline"
          label="Edit Compliance"
          icon="i-lucide-pencil"
          @click="editing = true"
        />
      </div>

      <!-- Zone 1 · positions.
           RISK WEARS A CHIP AND DUE DILIGENCE DOES NOT, the same asymmetry the
           detail header carries, and it means something: risk is a judgement
           with a bad option, so it takes a semantic tone; due diligence is a
           position in a process, and `Not Started` is not a failing — toning it
           would invent a threshold nobody set. The note below says so, sitting
           in the value column where it reads as a footnote on the zone rather
           than a paragraph hanging off one row. -->
      <dl class="space-y-2.5">
        <div class="sm:flex sm:items-baseline sm:gap-4">
          <dt class="w-32 shrink-0 text-2xs font-semibold uppercase tracking-wide text-surface-400">
            Due diligence
          </dt>
          <dd class="mt-0.5 text-[13px] text-surface-700 sm:mt-0 dark:text-surface-300">
            {{ partner.dueDiligenceStatus?.name ?? '—' }}
          </dd>
        </div>

        <div class="sm:flex sm:items-baseline sm:gap-4">
          <dt class="w-32 shrink-0 text-2xs font-semibold uppercase tracking-wide text-surface-400">
            Risk level
          </dt>
          <dd class="mt-0.5 sm:mt-0">
            <AppStatusChip
              v-if="partner.riskLevel"
              :tone="riskTone(partner.riskLevel.id)"
              :label="partner.riskLevel.name"
            />
            <span v-else class="text-[13px] text-surface-400">—</span>
          </dd>
        </div>

        <div class="sm:flex sm:gap-4">
          <div class="hidden w-32 shrink-0 sm:block" />
          <p class="text-2xs text-surface-400">
            Where the vetting process stands. It is not a verdict on the partner.
          </p>
        </div>
      </dl>

      <!-- Zone 2 · concerns. -->
      <dl class="mt-3 border-t border-surface-100 pt-3 dark:border-surface-700">
        <div class="sm:flex sm:items-baseline sm:gap-4">
          <dt class="w-32 shrink-0 text-2xs font-semibold uppercase tracking-wide text-surface-400">
            Red flags
          </dt>
          <dd class="mt-0.5 sm:mt-0">
            <div v-if="partner.redFlags.length" class="flex flex-wrap gap-1.5">
              <span
                v-for="flag in partner.redFlags"
                :key="flag.id"
                class="bg-red-50 px-2.5 py-1 text-xs font-medium text-red-700 dark:bg-red-950/40 dark:text-red-300"
              >
                {{ flag.name }}
              </span>
            </div>
            <!-- "None raised" rather than an em dash: a flag is something
                 somebody puts up, so its absence is an act that did not happen.
                 It is NOT toned as good news — nobody decided this partner is
                 clean, they just never flagged it. -->
            <p v-else class="text-[13px] text-surface-500 dark:text-surface-400">None raised</p>
          </dd>
        </div>
      </dl>

      <!-- Zone 3 · fit. -->
      <dl class="mt-3 space-y-2.5 border-t border-surface-100 pt-3 dark:border-surface-700">
        <div v-for="j in judgements" :key="j.role" class="sm:flex sm:items-baseline sm:gap-4">
          <dt class="w-32 shrink-0 text-2xs font-semibold uppercase tracking-wide" :class="j.tone">
            {{ j.label }}
          </dt>
          <dd class="mt-0.5 text-[13px] text-surface-700 sm:mt-0 dark:text-surface-300">
            <span v-if="j.areas">{{ j.areas }}</span>
            <span v-else class="text-surface-400">—</span>
          </dd>
        </div>
      </dl>

      <!-- Zone 4 · the sentence. Same row grammar as everything above it: the
           label says whose words these are, so the prose needs no italic to
           mark itself as a second voice. -->
      <dl class="mt-3 border-t border-surface-100 pt-3 dark:border-surface-700">
        <div class="sm:flex sm:items-baseline sm:gap-4">
          <dt class="w-32 shrink-0 text-2xs font-semibold uppercase tracking-wide text-surface-400">
            Recommendation
          </dt>
          <dd class="mt-0.5 text-[13px] leading-relaxed text-surface-700 sm:mt-0 dark:text-surface-300">
            <span v-if="partner.recommendationSummary">{{ partner.recommendationSummary }}</span>
            <span v-else class="text-surface-400">—</span>
          </dd>
        </div>
      </dl>
    </AppCard>

    <!-- ── THE TWO ACTS ──────────────────────────────────────────────────
         Separate cards because they are separate endpoints, and compact
         because each holds one fact, its provenance, and one control. The fact
         and the control share a row — they are the same subject, and stacking
         them cost a card's worth of height for nothing.

         These are the only facts on the tab that somebody PERFORMED, on a date,
         sometimes for a stated reason. Everything in the record above is simply
         true of the partner and has nobody to name. -->
    <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
      <AppCard label="Approval" icon="i-lucide-circle-check" padding="sm" :class="approvalTodo ? TODO_CARD : undefined">
        <div class="flex items-start justify-between gap-3">
          <p class="text-sm font-semibold" :class="approval.tone">{{ approval.fact }}</p>
          <!-- Under the record that justifies it. This sat in the page action
               row, two folds above the only surface saying what the current
               decision rested on. -->
          <PartnerApprovalActions :partner="partner" />
        </div>

        <p v-if="approval.signature" class="mt-2 text-2xs text-surface-500 dark:text-surface-400">
          {{ approval.signature }}
        </p>
        <p
          v-if="approval.reason"
          class="mt-1 text-xs leading-relaxed text-surface-600 dark:text-surface-300"
        >
          {{ approval.reason }}
        </p>
        <!-- The gate can be open without anybody having recorded opening it, so
             the absence is stated rather than left as a card that stops early.
             A closed gate with no record gets the to-do below instead. -->
        <p v-if="!approval.signature && !approval.reason && !approvalTodo" class="mt-2 text-2xs text-surface-400">
          No decision recorded
        </p>

        <!-- The open item: what closing it takes, under the fact it changes. -->
        <div
          v-if="approvalTodo"
          data-todo="approval"
          class="mt-3 bg-amber-50 px-3 py-2 text-xs leading-relaxed text-amber-700 dark:bg-amber-950/30 dark:text-amber-300"
        >
          {{ approvalTodo }}
        </div>
      </AppCard>

      <AppCard label="MoU" icon="i-lucide-file-pen" padding="sm" :class="mouTodo ? TODO_CARD : undefined">
        <div class="flex items-start justify-between gap-3">
          <p class="text-sm font-semibold" :class="mou.tone">{{ mou.fact }}</p>
          <PartnerMouActions :partner="partner" />
        </div>

        <p v-if="mou.signature" class="mt-2 text-2xs text-surface-500 dark:text-surface-400">
          {{ mou.signature }}
        </p>
        <p v-else-if="partner.mouSigned" class="mt-2 text-2xs text-surface-400">
          Signature not recorded
        </p>
        <!-- An unsigned MoU has no signature line to miss, so it gets no note. -->

        <!-- The open item: what closing it takes, under the fact it changes. -->
        <div
          v-if="mouTodo"
          data-todo="mou"
          class="mt-3 bg-amber-50 px-3 py-2 text-xs leading-relaxed text-amber-700 dark:bg-amber-950/30 dark:text-amber-300"
        >
          {{ mouTodo }}
        </div>
      </AppCard>
    </div>

    <PartnerComplianceModal v-if="canManage" v-model:visible="editing" :partner="partner" />
  </div>
</template>
