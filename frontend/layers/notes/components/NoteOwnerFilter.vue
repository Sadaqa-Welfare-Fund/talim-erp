<script setup lang="ts">
/**
 * NoteOwnerFilter — narrow the feed to one record, in two steps: the kind, then
 * the record.
 *
 * ONE CONTROL, NOT FIVE, and that is the whole point rather than a layout
 * preference.
 *
 * Values WITHIN one owner array are OR; two DIFFERENT owner arrays are AND. A
 * note carries exactly one owner, so `partnerIds=[a]&campaignIds=[b]` asks for a
 * note that is on a partner AND on a campaign — which cannot exist. EVERY pair
 * of owner kinds returns an empty feed.
 *
 * Five independent pickers would present that dead end as an ordinary thing to
 * do: two reasonable choices, no rows, and nothing on screen saying the
 * combination is the reason rather than the data. A caption explaining it would
 * be a plaster over a control that leads there at all.
 *
 * Two steps make it unreachable: one kind is selected, so one array is sent.
 *
 * Changing the kind CLEARS the record — the same rule `TaskOwnerPicker` carries,
 * for the same reason. The previous id would otherwise survive into the new
 * kind's field and produce a 400 naming a parameter the caller never touched.
 *
 * Clearing the kind clears the filter entirely, which is what a filter needs and
 * a create form does not — hence a separate component from `TaskOwnerPicker`
 * rather than a flag on it: that one requires both fields and offers no way to
 * mean "none".
 */
import type { NoteOwnerFilter } from '~~/layers/notes/stores/useNotesListStore'
import type { NoteOwnerKind } from '~~/layers/notes/types/note'
import { NOTE_OWNER_KINDS } from '~~/layers/notes/constants/note-owner'

const model = defineModel<NoteOwnerFilter | null>({ default: null })
const emit = defineEmits<{ change: [] }>()

/** The chosen kind, or null for "any record". */
const kind = ref<NoteOwnerKind | null>(model.value?.kind ?? null)
/** The chosen record within that kind. */
const ownerId = ref<string | undefined>(model.value?.id)

// THE rule this component exists for. A watcher is right here — nothing can act
// on the stale pair in the tick between, because the record control is
// re-rendered by the same change that clears it.
watch(kind, () => {
  ownerId.value = undefined
})

// Inbound, and the reason it exists: the page's reset button clears the store's
// owner (`resetFilters`), and a control that kept its own copy would go on
// showing a record the feed is no longer filtered by.
//
// Clearing `kind` is the whole fix — the watcher above cascades to `ownerId`,
// and the one below then computes `null` against a model that is already `null`,
// finds no change, and stays quiet, so the reset's own reload is the only fetch.
//
// Only the CLEAR is mirrored. Nothing outside sets an owner, and mirroring that
// too would need a flag to stop the cascade above from wiping the id it had just
// been handed.
watch(model, (next) => {
  if (next) return
  kind.value = null
})

// One filter out, or none. `kind` without a record is not a query the endpoint
// can express (there is no owner-KIND filter), so it sends nothing until both
// halves are present.
watch([kind, ownerId], () => {
  const next = kind.value && ownerId.value ? { kind: kind.value, id: ownerId.value } : null
  const changed = next?.kind !== model.value?.kind || next?.id !== model.value?.id
  if (!changed) return
  model.value = next
  emit('change')
})
</script>

<template>
  <div class="flex flex-wrap items-center gap-2">
    <USelectMenu
      v-model="kind"
      :items="NOTE_OWNER_KINDS"
      label-key="name"
      value-key="kind"
      placeholder="Any record"
      clear
      :search-input="false"
      size="sm"
      class="w-44"
    />

    <!-- The record control appears only once a kind is chosen. Unlike the create
         dialog, nothing here changes height in a way that moves a submit button
         under the pointer, so there is no reason to hold a disabled placeholder. -->
    <div v-if="kind" class="w-64 [&_label]:hidden">
      <ContactPartnerPicker v-if="kind === 'partner'" v-model:partner-id="ownerId" />
      <ProjectCampaignPicker v-else-if="kind === 'campaign'" v-model:campaign-id="ownerId" />
      <ProjectPicker v-else-if="kind === 'project'" v-model:project-id="ownerId" />
      <ContactPicker v-else-if="kind === 'contact'" v-model:contact-id="ownerId" />
      <TaskPicker v-else v-model:task-id="ownerId" />
    </div>
  </div>
</template>
