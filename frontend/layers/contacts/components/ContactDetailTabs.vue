<script setup lang="ts">
/**
 * ContactDetailTabs — the contact detail tab strip, modelled on
 * PartnerDetailTabs. `:unmount-on-hide` is load-bearing: without it every panel mounts on
 * page load, so the audit panel would fetch with its tab closed. It also
 * remounts panels on each open, keeping the trail fresh.
 *
 * The tabs hold the WORK done with the contact. Its facts live in
 * `ContactProfile`, beside the tabs on a desktop: Overview repeated the header
 * and Partner was a single link (now the role line's), so both tabs are gone.
 * On a phone there is no room beside them, so `profile` brings the facts back
 * as a Profile tab, opened first.
 *
 * FEEDBACK IS GONE rather than pending. It rendered an empty state and nothing
 * else, and no feedback resource is planned — a tab that only ever says "no
 * feedback yet" asserts that feedback is a thing being collected. Removed from
 * the campaign, project and contact strips together, for the same reason.
 */
import type { ContactDetail } from '~~/layers/contacts/types/contact'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'

const props = defineProps<{ contact: ContactDetail, profile?: boolean }>()

const { hasPermission } = useMyAccess()
const { canRead } = useSrmAccess()

/**
 * The audit trail records who acted on the contact — governance data rather
 * than contact data — so it is gated on `manage` even though it is a read,
 * mirroring the partner audit tab.
 */
const canSeeAudit = computed(() => hasPermission(srmPerm('contacts', 'manage')))
// Gated on TASK permissions, not contact ones — the tab renders task data.
const canSeeTasks = computed(() => canRead('tasks'))
// The Notes tab now renders real data, so it follows note permissions —
// offering it without them would show a tab that answers 403.
const canSeeNotes = computed(() => canRead('notes'))
// Same rule for Documents: the tab renders DOCUMENT data, so document
// permissions decide, not the owning record's.
const canSeeDocuments = computed(() => canRead('documents'))
// Why the Tasks tab may not take a new task, or null when it may.
//
// NO `contactAcceptsTasks` PREDICATE, unlike projects and campaigns. Those close
// by STATUS, and which statuses count as closed is not self-evident — it differs
// per lifecycle and was wrong once when a single shared list was tried, so it is
// worth a named, tested function. A contact closes by a boolean; a predicate
// here would return its own argument.
//
// Deactivation is REVERSIBLE (`setActive`), so the message names the action
// rather than only reporting the refusal — the same split the paused project
// makes against the terminal ones.
const taskCreateBlockedReason = computed<string | null>(() =>
  props.contact.isActive ? null : 'This contact is inactive — reactivate it to add tasks',
)

// `slot` names the template that renders each tab's panel.
const tabs = computed(() => [
  ...(props.profile ? [{ label: 'Profile', value: 'profile', slot: 'profile' as const }] : []),
  ...(canSeeTasks.value ? [{ label: 'Tasks', value: 'tasks', slot: 'tasks' as const }] : []),
  ...(canSeeNotes.value ? [{ label: 'Notes', value: 'notes', slot: 'notes' as const }] : []),
  ...(canSeeDocuments.value ? [{ label: 'Documents', value: 'documents', slot: 'documents' as const }] : []),
  ...(canSeeAudit.value ? [{ label: 'Audit Trail', value: 'audit', slot: 'audit' as const }] : []),
])

// Opens on the first tab this reader can see.
const firstTab = computed(() => tabs.value[0]?.value)
</script>

<template>
  <UTabs :items="tabs" :default-value="firstTab" variant="link" :unmount-on-hide="true">
    <template #profile>
      <div class="border border-surface-200 bg-surface-0 p-4 dark:border-surface-700 dark:bg-surface-800">
        <ContactProfile :contact="contact" />
      </div>
    </template>

    <!-- Tasks — lives in layers/tasks; resolved by cross-layer component
         auto-import, the same way the audit panel below is. The roster is NOT
         filtered by activeness; only creation is blocked. -->
    <template #tasks>
      <ContactTasksPanel
        :contact-id="contact.id"
        :contact-name="contact.name"
        :create-blocked-reason="taskCreateBlockedReason"
      />
    </template>

    <template #notes>
      <NotesPanel
        owner-kind="contact"
        :owner-id="contact.id"
        :owner-name="contact.name"
      />
    </template>

    <!-- Documents — lives in layers/documents; cross-layer component
         auto-import. Immediately after Notes, mirroring the sidebar where
         Documents sits under Notes in Records.
         No owner-state gate: a document is a record of fact, and the signed
         copy attached to a closed record is still the record. -->
    <template #documents>
      <DocumentsPanel owner-kind="contact" :owner-id="contact.id" :owner-name="contact.name" />
    </template>


    <template #audit>
      <ContactAuditTrailPanel :contact-id="contact.id" />
    </template>
  </UTabs>
</template>
