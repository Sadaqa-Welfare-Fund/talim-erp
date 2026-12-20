<script setup lang="ts">
/**
 * ProjectDetailTabs — the project detail tab strip. `:unmount-on-hide` so the audit panel
 * only fetches when its tab is opened.
 *
 * Overview comes first and is opened on every screen size: it holds the
 * project's facts (`ProjectProfile`), which left the desktop rail when the
 * lifecycle stepper took its room. The rest hold the WORK done on the project.
 * On a phone (`compact`) there is no rail, so Overview opens with the lifecycle
 * card — and with it the status actions and the pause — and leaves out the run,
 * which the identity heading the page already carries.
 *
 * FEEDBACK IS GONE rather than pending. It rendered an empty state and nothing
 * else, and no feedback resource is planned — a tab that only ever says "no
 * feedback yet" asserts that feedback is a thing being collected. Removed from
 * the campaign, project and contact strips together, for the same reason.
 */
import type { ProjectDetail } from '~~/layers/projects/types/project'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'
import { projectAcceptsTasks } from '~~/layers/tasks/constants/task-status'

const props = defineProps<{ project: ProjectDetail, compact?: boolean }>()

const { hasPermission } = useMyAccess()
const { canRead } = useSrmAccess()

const canSeeAudit = computed(() => hasPermission(srmPerm('projects', 'manage')))
// Gated on TASK permissions, not project ones — the tab renders task data. A
// caller who can manage projects but holds no task grant sees no tab, rather
// than an empty roster or a 403 toast that explains nothing.
const canSeeTasks = computed(() => canRead('tasks'))
// The Notes tab now renders real data, so it follows note permissions —
// offering it without them would show a tab that answers 403.
const canSeeNotes = computed(() => canRead('notes'))
// Same rule for Documents: the tab renders DOCUMENT data, so document
// permissions decide, not the owning record's.
const canSeeDocuments = computed(() => canRead('documents'))
// Why the Tasks tab may not take a new task, or null when it may. Computed here
// because this is where the project is owned — the panel knows nothing about
// project semantics, which is what lets the campaign panel reuse its shape.
//
// TWO REASONS, deliberately not sharing a message. A terminal project is final,
// so its tooltip states a fact; a pause is temporary and the caller can lift it,
// so its tooltip names the action instead of only reporting the refusal. Pause
// is a boolean on its own axis, which is why it is composed here rather than
// folded into `projectAcceptsTasks`.
const taskCreateBlockedReason = computed<string | null>(() => {
  if (!projectAcceptsTasks(props.project.status?.id))
    return 'Completed, rejected or cancelled projects take no new tasks'
  if (props.project.isPaused)
    return 'This project is paused — resume it to add tasks'
  return null
})

// `slot` names the template that renders each tab's panel.
const tabs = computed(() => [
  { label: 'Overview', value: 'overview', slot: 'overview' as const },
  ...(canSeeTasks.value ? [{ label: 'Tasks', value: 'tasks', slot: 'tasks' as const }] : []),
  ...(canSeeNotes.value ? [{ label: 'Notes', value: 'notes', slot: 'notes' as const }] : []),
  ...(canSeeDocuments.value ? [{ label: 'Documents', value: 'documents', slot: 'documents' as const }] : []),
  ...(canSeeAudit.value ? [{ label: 'Audit Trail', value: 'audit', slot: 'audit' as const }] : []),
])
</script>

<template>
  <UTabs :items="tabs" :default-value="tabs[0]?.value" variant="link" :unmount-on-hide="true">
    <template #overview>
      <div class="flex flex-col gap-4">
        <div v-if="compact" class="border border-surface-200 bg-surface-0 p-4 dark:border-surface-700 dark:bg-surface-800">
          <ProjectLifecycleCard :project="project" />
        </div>
        <div class="border border-surface-200 bg-surface-0 p-4 dark:border-surface-700 dark:bg-surface-800">
          <ProjectProfile :project="project" :compact="compact" />
        </div>
      </div>
    </template>

    <!-- Tasks — lives in layers/tasks; resolved by cross-layer component
         auto-import, the same way the audit panel below is. -->
    <template #tasks>
      <ProjectTasksPanel
        :project-id="project.id"
        :project-name="project.title"
        :create-blocked-reason="taskCreateBlockedReason"
      />
    </template>

    <template #notes>
      <NotesPanel
        owner-kind="project"
        :owner-id="project.id"
        :owner-name="project.title"
      />
    </template>

    <!-- Documents — lives in layers/documents; cross-layer component
         auto-import. Immediately after Notes, mirroring the sidebar where
         Documents sits under Notes in Records.
         No owner-state gate: a document is a record of fact, and the signed
         copy attached to a closed record is still the record. -->
    <template #documents>
      <DocumentsPanel owner-kind="project" :owner-id="project.id" :owner-name="project.title" />
    </template>


    <template #audit>
      <ProjectAuditTrailPanel :project-id="project.id" />
    </template>
  </UTabs>
</template>
