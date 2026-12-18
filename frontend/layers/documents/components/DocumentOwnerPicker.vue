<script setup lang="ts">
/**
 * DocumentOwnerPicker — choose WHAT a document attaches to, in two steps: the
 * kind of record, then the record.
 *
 * BOTH REQUIRED, AND ASKED UP FRONT. Unlike a note, a document with no owner is
 * not a legal state the UI declines to offer — the API refuses it outright, and
 * there is no endpoint for attaching one afterwards. So the owner is part of the
 * upload rather than something to fill in later.
 *
 * NOT `DocumentOwnerFilter`, which looks the same and cannot serve. That one is
 * a filter: clearable, holding `{ kind, id } | null` as one model because the
 * store holds one value, with "none" as its resting state. This is a form
 * control — two separate models so the form marks each half invalid on its own,
 * and no way to mean "none". The same split `NoteOwnerPicker` and
 * `NoteOwnerFilter` carry.
 *
 * NO ELIGIBILITY PREDICATE. `TaskOwnerPicker` disables records that cannot take
 * new work, because a task is future work and is pointless on a closed record. A
 * document is a record of fact — the signed MoU of a partner who has since been
 * archived is exactly the document worth keeping — so every record is offered.
 *
 * Each entity picker renders its own label ("Partner *", "Project *", …), which
 * is right the moment after a kind is chosen, so this component labels only the
 * kind.
 */
import type { DocumentOwnerKind } from '~~/layers/documents/types/document'
import { DOCUMENT_OWNER_KINDS } from '~~/layers/documents/constants/document-owner'

const kind = defineModel<DocumentOwnerKind | null>('kind', { default: null })
const ownerId = defineModel<string | undefined>('ownerId')

withDefaults(
  defineProps<{ kindInvalid?: boolean, ownerInvalid?: boolean }>(),
  { kindInvalid: false, ownerInvalid: false },
)

// THE rule this component exists for: the previous id must not survive into the
// new kind's field, where it would be sent as the wrong parameter and produce a
// 400 naming something the caller never touched. A watcher is right here —
// nothing can act on the stale pair in the tick between, because the record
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
        :items="DOCUMENT_OWNER_KINDS"
        label-key="name"
        value-key="kind"
        placeholder="Select a type"
        :color="kindInvalid ? 'error' : undefined"
        :highlight="kindInvalid"
        @update:model-value="kind = $event"
      />
      <small v-if="kindInvalid" class="text-rose-500">Choose what this document belongs to</small>
    </div>

    <!-- Disabled rather than hidden before a kind is chosen, so the dialog does
         not change height when one is picked — which would move the submit
         button under a pointer already travelling towards it. -->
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
        :invalid="ownerInvalid"
      />
      <ProjectCampaignPicker
        v-else-if="kind === 'campaign'"
        v-model:campaign-id="ownerId"
      />
      <ProjectPicker
        v-else-if="kind === 'project'"
        v-model:project-id="ownerId"
        :invalid="ownerInvalid"
      />
      <ContactPicker
        v-else-if="kind === 'contact'"
        v-model:contact-id="ownerId"
        :invalid="ownerInvalid"
      />
      <TaskPicker
        v-else
        v-model:task-id="ownerId"
        label="Task *"
        :invalid="ownerInvalid"
      />
      <small v-if="ownerInvalid" class="text-rose-500">Choose a record</small>
    </div>
  </div>
</template>
