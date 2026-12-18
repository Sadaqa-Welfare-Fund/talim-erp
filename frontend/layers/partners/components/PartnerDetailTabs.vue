<script setup lang="ts">
import type { PartnerDetail } from '~~/layers/partners/types/partner'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'
import { partnerAcceptsTasks } from '~~/layers/tasks/constants/task-status'
import { isUsableForNewProjects, needsBankAccount } from '~~/layers/partners/constants/partner-status'
import { usePartnerFootprint } from '~~/layers/partners/composables/usePartnerFootprint'

/**
 * `compact` is the phone layout: there is no rail, so the rail's other blocks —
 * assessment, onboarding, reach, tags — open the Overview tab, in rail order.
 */
const props = defineProps<{ partner: PartnerDetail, compact?: boolean }>()

const { hasPermission } = useMyAccess()
const { canRead } = useSrmAccess()

// A suspended or archived partner accepts no new work — the create/designate
// actions in the Contacts and Projects tabs are disabled for those states.
const writable = computed(() => !['Suspended', 'Archived'].includes(props.partner.status.id))

// Usable on a new project: Active AND approved — the same gate the project
// pickers filter on and the backend enforces on create.
const assignable = computed(() => isUsableForNewProjects(props.partner))

/**
 * The audit trail records who acted on a partner, which is governance data
 * rather than partner data — so it is gated on the manage permission even
 * though it is a read. A user with only `partners.read` sees the partner but
 * not its history.
 */
const canSeeAudit = computed(() => hasPermission(srmPerm('partners', 'manage')))

/**
 * Contacts are a separate resource with their own endpoint and their own
 * permission, so the tab answers to `contacts.read` rather than to whatever let
 * the user open the partner.
 */
const canSeeContacts = computed(() => hasPermission(srmPerm('contacts', 'read')))

/** Projects are their own resource too, with their own permission. */
const canSeeProjects = computed(() => hasPermission(srmPerm('projects', 'read')))
// Read OR manage, via useSrmAccess — the neighbouring tabs above check `read`
// alone, which misses a manage-only caller. Not changing theirs here.
const canSeeTasks = computed(() => canRead('tasks'))
// The Notes tab now renders real data, so it follows note permissions —
// offering it without them would show a tab that answers 403.
const canSeeNotes = computed(() => canRead('notes'))
// Same rule for Documents: the tab renders DOCUMENT data, so document
// permissions decide. A caller who may read a partner need not be able to read
// its documents.
const canSeeDocuments = computed(() => canRead('documents'))
/**
 * Assessment renders PARTNER data — what this partner scores and what assessors
 * have recorded about it — so the partner permission decides, unlike the three
 * tabs above.
 *
 * IT USED TO BE THE CATALOGUE'S, and that was right for what the tab used to be:
 * a list of the criteria a type is judged on, read from the catalogue endpoint.
 * The score endpoint now returns those criteria TOGETHER WITH the figures behind
 * `srm:partners.read`, precisely so that assessing a partner needs no catalogue
 * grant — which is the one grant an assessor is least likely to hold. Gating on
 * it hid the tab from exactly the people it exists for.
 */
const canSeeAssessment = computed(() => canRead('partners'))
// Reuses the page's EXISTING `writable` rather than adding a predicate: the rule
// is already computed for the contacts and projects triggers, and a fourth owner
// that re-derived it could drift from them.
//
// Worded FLATLY, matching those two neighbours, even though suspension and
// archival are both reversible for a partner. A third trigger phrased as an
// instruction would read as an accident on one screen — and unsuspending a
// partner is a compliance decision, not a step the task's author takes.
// Now via the named predicate rather than the page's `writable`: the create
// DIALOG needs the same rule, and a rule with two callers belongs where both can
// reach it. `writable` stays for the contacts and projects triggers — the two
// coincide today and are free to diverge.
const taskCreateBlockedReason = computed<string | null>(() =>
  partnerAcceptsTasks(props.partner.status?.id)
    ? null
    : 'Suspended or archived partners cannot take new tasks',
)

/**
 * The Overview's figures and recent projects. Owned HERE rather than by the
 * Overview, which unmounts with its tab: the recent projects' total also badges
 * the Projects tab, so one request serves both and switching tabs does not
 * refetch. Gated on the same checks as the tabs, so a module the caller cannot
 * open is not asked about either.
 */
const footprint = usePartnerFootprint(
  () => props.partner.id,
  () => ({ projects: canSeeProjects.value, contacts: canSeeContacts.value, tasks: canSeeTasks.value }),
)

/**
 * How many projects the partner has, on the Projects tab. Neutral — a count,
 * not an alert. ABSENT at zero, while loading and on failure: no figure is
 * better than a wrong one.
 */
const projectsBadge = computed(() => {
  const recent = footprint.recent
  if (recent?.status !== 'ready' || !recent.total) return undefined
  const n = recent.total
  return {
    label: n,
    color: 'neutral' as const,
    variant: 'soft' as const,
    'aria-label': `${n} ${n === 1 ? 'project' : 'projects'}`,
  }
})

// No placeholder tabs remain. Every tab in the strip renders real data, and each
// kept both its key and its position as it was filled in, so no landing tab ever
// moved under a user:
//
//   Overview    was an empty state, now the partner's footprint and details
//   Feedback    removed — Assessment answers the question it stood in for
//   Compliance  was "coming soon", now the compliance slice

/**
 * Open compliance items — an unsigned MoU, a missing approval — counted onto the
 * Compliance tab as a notification-style badge, so the reader knows the tab
 * holds something to act on without opening it. Amber, the tone the cards it
 * points at wear, and the header's availability banner too — an open item is
 * an attention state, not an error. ABSENT at zero: a "0" would announce the
 * absence of news.
 */
const pendingCompliance = computed(
  () => [!props.partner.mouSigned, !props.partner.approvedForNewProjects].filter(Boolean).length,
)
const complianceBadge = computed(() => {
  const n = pendingCompliance.value
  if (!n) return undefined
  return {
    label: n,
    color: 'warning' as const,
    variant: 'solid' as const,
    'aria-label': `${n} compliance ${n === 1 ? 'item' : 'items'} pending`,
  }
})

/**
 * See `needsBankAccount`. Same amber badge as Compliance, but "!" rather than a
 * count: beside "Bank Accounts" a figure reads as how many accounts exist.
 */
const needsAccount = computed(() => needsBankAccount(props.partner))
const bankBadge = computed(() => {
  if (!needsAccount.value) return undefined
  return {
    label: '!',
    color: 'warning' as const,
    variant: 'solid' as const,
    'aria-label': 'No bank account on file',
  }
})

/**
 * TEN TABS STAY ON ONE ROW and scroll sideways when they do not fit, at every
 * width. Wrapping was tried first, to keep Compliance and its badge in view at
 * ~800px; a second row of tabs read as a second strip, and on a phone it took
 * three or four rows before any content. The badge past the edge is accepted:
 * it is a scroll away.
 *
 * `shrink-0` on each trigger is load-bearing: Nuxt UI's triggers are `min-w-0`
 * with a truncating label, so without it the row squeezes labels to "Compl…"
 * instead of overflowing.
 *
 * Each active trigger draws its own underline — on an `::after`, as Nuxt UI's
 * own indicator-less fallback does — rather than the sliding indicator. Not a
 * box-shadow: Ledger is flat, and `ledger-callsites.test.ts` forbids shadow
 * classes.
 */
const tabsUi = {
  list: 'flex-nowrap overflow-x-auto',
  indicator: 'hidden',
  // `bottom-0!`: Nuxt UI's own fallback offsets the line by one spacing step
  // for its padded list, with a more specific selector; this list has no padding.
  trigger: 'relative shrink-0 data-[state=active]:after:absolute data-[state=active]:after:inset-x-0 data-[state=active]:after:bottom-0! data-[state=active]:after:h-px data-[state=active]:after:bg-primary',
}

// `slot` names the template that renders each tab's panel.
const stripTabs = computed(() => [
  { label: 'Overview', value: 'overview', slot: 'overview' as const },
  ...(canSeeContacts.value ? [{ label: 'Contacts', value: 'contacts', slot: 'contacts' as const }] : []),
  ...(canSeeProjects.value ? [{ label: 'Projects', value: 'projects', slot: 'projects' as const, badge: projectsBadge.value }] : []),
  ...(canSeeTasks.value ? [{ label: 'Tasks', value: 'tasks', slot: 'tasks' as const }] : []),
  ...(canSeeNotes.value ? [{ label: 'Notes', value: 'notes', slot: 'notes' as const }] : []),
  ...(canSeeDocuments.value ? [{ label: 'Documents', value: 'documents', slot: 'documents' as const }] : []),
  // SINGULAR: the subject, not a collection. The tab holds one standing
  // judgement of this partner, which many ratings feed into — "Assessments"
  // would name the ratings, and they are the evidence rather than the thing.
  // Kept singular through the change from criteria to scores, because the
  // reason survived the reason it was first given for.
  ...(canSeeAssessment.value ? [{ label: 'Assessment', value: 'assessment', slot: 'assessment' as const }] : []),
  { label: 'Compliance', value: 'compliance', slot: 'compliance' as const, badge: complianceBadge.value },
])

/**
 * THE MORE MENU holds the two tabs read least on a partner — where to pay it and
 * who changed it — so the strip ends at Compliance and fits beside the rail.
 * Same values, same gates: choosing an entry sets the one `active` value the
 * strip uses, and its panel renders under the strip as any tab's would. The
 * bank "!" rides on its entry AND on More, so folding the tab away does not
 * hide the warning. No entries, no button.
 */
const overflowTabs = computed(() => [
  { label: 'Bank Accounts', value: 'bank', badge: bankBadge.value },
  ...(canSeeAudit.value ? [{ label: 'Audit Trail', value: 'audit', badge: undefined }] : []),
])

const active = ref<string | number>('overview')

const moreItems = computed(() => overflowTabs.value.map((t) => ({
  label: t.label,
  value: t.value,
  badge: t.badge,
  onSelect: () => { active.value = t.value },
})))

/** The overflow tab that is open, if any — More shows as active while it is. */
const activeOverflow = computed(() => overflowTabs.value.find((t) => t.value === active.value))
</script>

<template>
  <!--
    `:unmount-on-hide` is load-bearing, not cosmetic: without it UTabs mounts
    EVERY panel and merely hides the inactive ones, so the audit panel would fetch
    on page load with its tab closed. It also means panels remount on each open,
    which is what keeps the trail fresh after the user acts on the partner.
  -->
  <div class="flex flex-col gap-2">
  <UTabs v-model="active" :items="stripTabs" variant="link" :unmount-on-hide="true" :ui="tabsUi">
    <!-- More sits IN the list, after the last trigger, styled as one. It is a
         menu button, not a tab: it opens the menu, and the entry chosen opens
         the panel. -->
    <template #list-trailing>
      <UDropdownMenu v-if="moreItems.length" :items="moreItems" :content="{ align: 'end' }">
        <UButton
          data-test="tabs-more"
          aria-haspopup="menu"
          color="neutral"
          variant="link"
          trailing-icon="i-lucide-chevron-down"
          :data-active="activeOverflow ? 'true' : undefined"
          :class="[
            'relative shrink-0 px-3 py-1.5 text-sm font-medium',
            activeOverflow
              ? 'text-primary after:absolute after:inset-x-0 after:bottom-0 after:h-px after:bg-primary'
              : 'text-muted hover:text-default',
          ]"
        >
          More
          <UBadge v-if="bankBadge" size="sm" v-bind="bankBadge" />
        </UButton>
        <template #item-trailing="{ item }">
          <UBadge v-if="item.badge" size="sm" v-bind="item.badge" />
        </template>
      </UDropdownMenu>
    </template>

    <!-- Footprint, the judgements, recent projects, Details and the record —
         one sheet, as the project's Overview. "View all" opens Projects. -->
    <template #overview>
      <div class="flex flex-col gap-4">
        <!-- Phone: the rail's blocks, in rail order. Their own gates still hold —
             the onboarding's step actions answer to manage inside the card. -->
        <div
          v-if="compact"
          data-test="partner-overview-rail"
          class="flex flex-col border border-surface-200 bg-surface-0 dark:border-surface-700 dark:bg-surface-800"
        >
          <div class="flex items-center justify-end p-4">
            <PartnerAssessmentScore :score="partner.assessmentScore" />
          </div>
          <PartnerOnboardingCard :partner="partner" class="border-t border-surface-200 p-4 dark:border-surface-700" />
          <PartnerReach :partner="partner" class="border-t border-surface-200 p-4 dark:border-surface-700" />
          <PartnerTags :partner="partner" class="border-t border-surface-200 px-4 py-4! dark:border-surface-700" />
        </div>
        <div class="border border-surface-200 bg-surface-0 p-4 dark:border-surface-700 dark:bg-surface-800">
          <PartnerOverview :partner="partner" :footprint="footprint" @view-projects="active = 'projects'" />
        </div>
      </div>
    </template>
    <template #contacts>
      <!-- The DESIGNATED primary contact leads, then the full roster. -->
      <PartnerPrimaryContactCard :contact="partner.primaryContact" :partner-id="partner.id" :writable="writable" />
      <PartnerContactsPanel :partner-id="partner.id" :partner-name="partner.name" :writable="writable" />
    </template>
    <template #projects>
      <PartnerProjectsPanel :partner-id="partner.id" :partner-name="partner.name" :writable="writable" :assignable="assignable" />
    </template>
    <!-- Tasks — lives in layers/tasks; cross-layer component auto-import. -->
    <template #tasks>
      <PartnerTasksPanel
        :partner-id="partner.id"
        :partner-name="partner.name"
        :create-blocked-reason="taskCreateBlockedReason"
      />
    </template>

    <!-- `PartnerNotesPanel`, not `NotesPanel` directly: this tab shows the
         partner's notes AND its contacts', and something has to name the
         contacts — the panel does not discover relationships for itself. The
         wrapper does the naming, and lives inside the tab so the roster is
         fetched when the tab is opened rather than when the page loads. -->
    <template #notes>
      <PartnerNotesPanel :partner-id="partner.id" :partner-name="partner.name" />
    </template>

    <!-- Documents — lives in layers/documents; cross-layer component
         auto-import. Follows Notes, mirroring the sidebar, where Documents
         sits under Notes in Records.
         A partner's status never gates uploading one: the signed agreement of
         a partner since suspended is exactly the record worth keeping, which
         is why this panel takes no owner-state gate where the tasks one does. -->
    <template #documents>
      <DocumentsPanel
        owner-kind="partner"
        :owner-id="partner.id"
        :owner-name="partner.name"
      />
    </template>
    <template #assessment>
      <!-- Driven by the partner id. The type rides along for COPY ONLY — an
           empty criteria list is a gap in the catalogue, and naming the type
           with the gap is what makes that message actionable. -->
      <PartnerAssessmentPanel :partner-id="partner.id" :partner-type="partner.partnerType" />
    </template>

    <!-- The read side of `PUT /api/partners/{id}/compliance`, plus the two
         governance acts that have their own endpoints. The judgements and the
         recommendation are the rest of that write and live in
         `PartnerDecisionSummary` on the Overview tab — so this tab does not
         repeat them. -->
    <template #compliance>
      <PartnerCompliancePanel :partner="partner" />
    </template>
  </UTabs>

  <!-- The overflow panels, outside UTabs because their triggers are not in the
       strip. `v-if`, as `:unmount-on-hide` does for the rest: the audit panel
       fetches on mount, and remounting keeps it fresh. -->
  <div v-if="activeOverflow" role="tabpanel" :aria-label="activeOverflow.label" class="w-full">
    <PartnerBankAccountsPanel v-if="active === 'bank'" :partner="partner" :needs-account="needsAccount" />
    <PartnerAuditTrailPanel v-else-if="active === 'audit'" :partner-id="partner.id" />
  </div>
  </div>
</template>
