<script setup lang="ts">
/**
 * TaskOwnerPicker — choose WHAT a task attaches to, in two steps: the kind of
 * record, then the record.
 *
 * Both are REQUIRED. The API accepts a task with no owner at all, and this
 * control deliberately does not offer that: a task attached to nothing surfaces
 * only in `/tasks`, never in the context where someone would look for it.
 *
 * EXISTS SO ONE RULE HAS ONE HOME. Changing the kind must CLEAR the record —
 * otherwise the previous id survives into the new kind's field:
 *
 *     Attach to [Partner ▾] → "Acme Relief"
 *     Attach to [Project ▾] → Acme's id, sent as projectId
 *                           → 400 naming a field the caller never touched
 *
 * Wiring four pickers straight into a form would put that rule in the form,
 * where the next form would have to remember it.
 *
 * Each entity picker renders its own label ("Partner *", "Project *", …), which
 * is exactly right the moment after a kind is chosen — so this component labels
 * only the kind.
 *
 * ELIGIBILITY IS SUPPLIED, NOT DISCOVERED. The pickers show every record and
 * disable the ones this control says cannot take a task, so the rule the panels
 * enforce is the rule the dialog enforces. It is passed as a predicate because
 * the endpoints cannot express it: `status` takes ONE value, while the useful
 * sets are a union (partner: "Draft OR Active") or an exclusion (project: not
 * Completed/Rejected/Cancelled) — and `isPaused` is a separate axis no filter
 * reaches. Every field needed is already on the list row.
 *
 * NOT `assignableOnly` on the partner picker, which looks like the ready-made
 * answer and is not: it adds `approvedForNewProjects`, a PROJECT gate. A partner
 * not approved for new projects takes tasks perfectly well.
 */
import type { TaskOwnerKind } from '~~/layers/tasks/constants/task-owner'
import type { PartnerListItem } from '~~/layers/partners/types/partner'
import type { Project } from '~~/layers/projects/types/project'
import { projectAcceptsTasks, partnerAcceptsTasks } from '~~/layers/tasks/constants/task-status'

const kind = defineModel<TaskOwnerKind | null>('kind', { default: null })
const ownerId = defineModel<string | undefined>('ownerId')

withDefaults(
  defineProps<{ kindInvalid?: boolean, ownerInvalid?: boolean }>(),
  { kindInvalid: false, ownerInvalid: false },
)

/**
 * No "not linked" option: both fields are required, so there is nothing here to
 * mean "none". Hand-written rather than catalogue-backed, the shape
 * `contacts/index.vue` uses for its own fixed axis.
 */
const kindOptions: { name: string, value: TaskOwnerKind, icon: string }[] = [
  { name: 'Partner', value: 'partner', icon: 'i-lucide-building-2' },
  { name: 'Campaign', value: 'campaign', icon: 'i-lucide-megaphone' },
  { name: 'Project', value: 'project', icon: 'i-lucide-folder' },
  { name: 'Contact', value: 'contact', icon: 'i-lucide-id-card' },
]

/**
 * The same rules the four tasks panels apply to their create triggers, so a
 * record the panel refuses cannot be reached through the dialog either.
 *
 * Campaign and contact need none here: their pickers already narrow server-side
 * — campaigns to Active, contacts to active — which happens to be expressible as
 * a single positive filter value in both cases.
 */
function partnerEligible(p: PartnerListItem): boolean {
  return partnerAcceptsTasks(p.status?.id)
}
function projectEligible(p: Project): boolean {
  return projectAcceptsTasks(p.status?.id) && !p.isPaused
}

// THE rule this component exists for. A watcher is right here — unlike a filter
// reset, nothing can act on the stale pair in the tick between: the record
// control is re-rendered by the same change that clears it.
watch(kind, () => {
  ownerId.value = undefined
})
</script>

<template>
  <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
    <div class="flex flex-col gap-1">
      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Attach to *</label>
      <!-- USelect's model has no `null`; "nothing chosen" is `null` here,
           so it goes in as `undefined` and is written back by hand. -->
      <USelect
        :model-value="kind ?? undefined"
        :items="kindOptions"
        label-key="name"
        value-key="value"
        placeholder="Select a type"
        :color="kindInvalid ? 'error' : undefined"
        :highlight="kindInvalid"
        @update:model-value="kind = $event"
      />
      <small v-if="kindInvalid" class="text-rose-500">Choose what this task belongs to</small>
    </div>

    <!-- Disabled rather than hidden before a kind is chosen, so the dialog does
         not change height when one is picked. -->
    <div v-if="!kind" class="flex flex-col gap-1">
      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Record *</label>
      <USelect disabled placeholder="Choose a type first" :items="[]" />
      <small v-if="ownerInvalid" class="text-rose-500">Choose a record</small>
    </div>

    <div v-else class="flex flex-col gap-1">
      <ContactPartnerPicker
        v-if="kind === 'partner'"
        v-model:partner-id="ownerId"
        required
        :eligible="partnerEligible"
        :invalid="ownerInvalid"
      />
      <ProjectCampaignPicker
        v-else-if="kind === 'campaign'"
        v-model:campaign-id="ownerId"
      />
      <ProjectPicker
        v-else-if="kind === 'project'"
        v-model:project-id="ownerId"
        :eligible="projectEligible"
        :invalid="ownerInvalid"
      />
      <ContactPicker
        v-else
        v-model:contact-id="ownerId"
        :invalid="ownerInvalid"
      />
      <small v-if="ownerInvalid" class="text-rose-500">Choose a record</small>
    </div>
  </div>
</template>
