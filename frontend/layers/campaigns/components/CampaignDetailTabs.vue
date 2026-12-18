<script setup lang="ts">
/**
 * CampaignDetailTabs — the campaign detail tab strip. `:unmount-on-hide` so the audit panel
 * only fetches when its tab is opened.
 *
 * The tabs hold the WORK done under the campaign; it opens on Projects. Its facts
 * live in `CampaignProfile`, beside the tabs on a desktop, so Overview (which
 * repeated the header) is gone. On a phone there is no room beside them, so
 * `profile` brings the facts back as an About tab, opened first.
 *
 * FEEDBACK IS GONE rather than pending. It rendered an empty state and nothing
 * else, and no feedback resource is planned for a campaign — a tab that only
 * ever says "no feedback yet" asserts that feedback is a thing being collected.
 */
import type { CampaignDetail } from '~~/layers/campaigns/types/campaign'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'
import { campaignAcceptsTasks } from '~~/layers/tasks/constants/task-status'

const props = defineProps<{ campaign: CampaignDetail, profile?: boolean }>()

const { hasPermission } = useMyAccess()
const { canRead } = useSrmAccess()

const canSeeAudit = computed(() => hasPermission(srmPerm('campaigns', 'manage')))
// Gated on TASK permissions, not campaign ones — the tab renders task data.
const canSeeTasks = computed(() => canRead('tasks'))
// The Notes tab now renders real data, so it follows note permissions —
// offering it without them would show a tab that answers 403.
const canSeeNotes = computed(() => canRead('notes'))
// Same rule for Documents: the tab renders DOCUMENT data, so document
// permissions decide, not the owning record's.
const canSeeDocuments = computed(() => canRead('documents'))
// Why the Tasks tab may not take a new task, or null when it may. A campaign has
// no pause axis, so unlike a project this is a single reason with a single
// message. Same closed set as `writable` above, so the two tabs on this page
// cannot disagree about whether the campaign is open for new work.
const taskCreateBlockedReason = computed<string | null>(() =>
  campaignAcceptsTasks(props.campaign.status.id)
    ? null
    : 'Completed or archived campaigns take no new tasks',
)

// A completed or archived campaign takes no new projects — the Create action on
// the Projects tab is disabled for those states.
const writable = computed(() => !['Completed', 'Archived'].includes(props.campaign.status.id))

// `slot` names the template that renders each tab's panel.
const tabs = computed(() => [
  ...(props.profile ? [{ label: 'About', value: 'about', slot: 'about' as const }] : []),
  { label: 'Projects', value: 'projects', slot: 'projects' as const },
  ...(canSeeTasks.value ? [{ label: 'Tasks', value: 'tasks', slot: 'tasks' as const }] : []),
  ...(canSeeNotes.value ? [{ label: 'Notes', value: 'notes', slot: 'notes' as const }] : []),
  ...(canSeeDocuments.value ? [{ label: 'Documents', value: 'documents', slot: 'documents' as const }] : []),
  ...(canSeeAudit.value ? [{ label: 'Audit Trail', value: 'audit', slot: 'audit' as const }] : []),
])
</script>

<template>
  <UTabs :items="tabs" :default-value="tabs[0]?.value" variant="link" :unmount-on-hide="true">
    <template #about>
      <div class="border border-surface-200 bg-surface-0 p-4 dark:border-surface-700 dark:bg-surface-800">
        <CampaignProfile :campaign="campaign" compact />
      </div>
    </template>

    <template #projects>
      <CampaignProjectsPanel
        :campaign-id="campaign.id"
        :campaign-name="campaign.name"
        :writable="writable"
      />
    </template>
    <!-- Tasks — lives in layers/tasks; resolved by cross-layer component
         auto-import, the same way the projects panel above is. -->
    <template #tasks>
      <CampaignTasksPanel
        :campaign-id="campaign.id"
        :campaign-name="campaign.name"
        :create-blocked-reason="taskCreateBlockedReason"
      />
    </template>

    <template #notes>
      <NotesPanel
        owner-kind="campaign"
        :owner-id="campaign.id"
        :owner-name="campaign.name"
      />
    </template>

    <!-- Documents — lives in layers/documents; cross-layer component
         auto-import. Immediately after Notes, mirroring the sidebar where
         Documents sits under Notes in Records.
         No owner-state gate: a document is a record of fact, and the signed
         copy attached to a closed record is still the record. -->
    <template #documents>
      <DocumentsPanel owner-kind="campaign" :owner-id="campaign.id" :owner-name="campaign.name" />
    </template>

    <template #audit>
      <CampaignAuditTrailPanel :campaign-id="campaign.id" />
    </template>
  </UTabs>
</template>
