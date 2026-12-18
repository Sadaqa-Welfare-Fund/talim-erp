<script setup lang="ts">
/**
 * NoteOwnerPicker — choose WHAT a note attaches to, in two steps: the kind of
 * record, then the record.
 *
 * The twin of `TaskOwnerPicker`, and it parts from it on ONE rule that matters:
 * ELIGIBILITY. That control disables records that cannot take new work —
 * a completed project, a suspended partner — because a task is future work and
 * is pointless on a closed record. A note is the opposite: it is a record of
 * fact, most valuable precisely on a closed record. "Cancelled because the
 * partner withdrew" is written AFTER the cancellation.
 *
 * So every record of the chosen kind is offered, and no `eligible` predicate is
 * passed to any picker. The `notes` capability states this as a requirement; it
 * is not an omission here.
 *
 * ALSO NOT `NoteOwnerFilter`, which looks similar and cannot serve. That one is
 * a FILTER: clearable, holds `{ kind, id } | null` as one model because the
 * store holds one value, and "none" is its resting state. This one is a form
 * control: both halves REQUIRED, two separate models so the form can mark each
 * invalid on its own, and no way to mean "none".
 *
 * EXISTS SO ONE RULE HAS ONE HOME. Changing the kind must CLEAR the record —
 * otherwise the previous id survives into the new kind's field:
 *
 *     Attach to [Partner ▾] → "Acme Relief"
 *     Attach to [Project ▾] → Acme's id, sent as projectId
 *                           → 400 naming a field the caller never touched
 *
 * Both are REQUIRED, and here that only mirrors the endpoint: a write with no
 * owner is refused with the same 400 as a write with two. Asking for the pair up
 * front turns that rejection into a form error nobody reaches, rather than a
 * toast after the note was already typed.
 *
 * Each entity picker renders its own label ("Partner *", "Project *", …), which
 * is exactly right the moment after a kind is chosen — so this component labels
 * only the kind.
 */
import type { NoteOwnerKind } from '~~/layers/notes/types/note'
import { NOTE_OWNER_KINDS } from '~~/layers/notes/constants/note-owner'

const kind = defineModel<NoteOwnerKind | null>('kind', { default: null })
const ownerId = defineModel<string | undefined>('ownerId')

withDefaults(
  defineProps<{ kindInvalid?: boolean, ownerInvalid?: boolean }>(),
  { kindInvalid: false, ownerInvalid: false },
)

// THE rule this component exists for. A watcher is right here — nothing can act
// on the stale pair in the tick between, because the record control is
// re-rendered by the same change that clears it.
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
        :items="NOTE_OWNER_KINDS"
        label-key="name"
        value-key="kind"
        placeholder="Select a type"
        :color="kindInvalid ? 'error' : undefined"
        :highlight="kindInvalid"
        @update:model-value="kind = $event"
      />
      <small v-if="kindInvalid" class="text-rose-500">Choose what this note belongs to</small>
    </div>

    <!-- Disabled rather than hidden before a kind is chosen, so the dialog does
         not change height when one is picked — which would move the submit
         button under a pointer already on its way there. -->
    <div v-if="!kind" class="flex flex-col gap-1">
      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Record *</label>
      <USelect disabled placeholder="Choose a type first" :items="[]" />
      <small v-if="ownerInvalid" class="text-rose-500">Choose a record</small>
    </div>

    <!-- No `eligible` on any of these: see the note at the top. Every record
         takes a note, whatever state it is in. -->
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
