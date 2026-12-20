<script setup lang="ts">
/**
 * DocumentOwnerFilter — narrow the list to one record, in two steps: the kind,
 * then the record.
 *
 * ONE CONTROL, NOT FIVE, and that is the point rather than a layout choice.
 *
 * The endpoint's owner filters are OR, including ACROSS parameters:
 * `partnerIds=[a]&campaignIds=[b]` returns documents on a OR on b. Five
 * independent pickers would let someone fill two and WIDEN the result, while
 * every instinct about filters says a second choice narrows it. That exact
 * confusion was reported on notes before the same guard went in there.
 *
 * Two steps make it unreachable: one kind selected means one array sent.
 *
 * Changing the kind CLEARS the record, so the previous id cannot survive into
 * the new kind's field and produce a 400 naming a parameter nobody touched.
 *
 * The twin of `NoteOwnerFilter`. Not shared with it: each layer owns the shape
 * of the references it reads, and the two are free to diverge — this one will
 * gain nothing from a notes decision and vice versa.
 */
import type { DocumentOwnerFilter } from '~~/layers/documents/stores/useDocumentsListStore'
import type { DocumentOwnerKind } from '~~/layers/documents/types/document'
import { DOCUMENT_OWNER_KINDS } from '~~/layers/documents/constants/document-owner'

const model = defineModel<DocumentOwnerFilter | null>({ default: null })
const emit = defineEmits<{ change: [] }>()

/** The chosen kind, or null for "any record". */
const kind = ref<DocumentOwnerKind | null>(model.value?.kind ?? null)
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
// showing a record the list is no longer filtered by.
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

// One filter out, or none. A kind with no record is not a query the endpoint can
// express — there is no owner-KIND filter — so nothing is sent until both halves
// are present.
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
      :items="DOCUMENT_OWNER_KINDS"
      label-key="name"
      value-key="kind"
      placeholder="Any record"
      clear
      :search-input="false"
      size="sm"
      class="w-44"
    />

    <!-- The record control appears only once a kind is chosen. The pickers render
         their own labels, which a filter row has no room for. -->
    <div v-if="kind" class="w-64 [&_label]:hidden">
      <ContactPartnerPicker v-if="kind === 'partner'" v-model:partner-id="ownerId" />
      <ProjectCampaignPicker v-else-if="kind === 'campaign'" v-model:campaign-id="ownerId" />
      <ProjectPicker v-else-if="kind === 'project'" v-model:project-id="ownerId" />
      <ContactPicker v-else-if="kind === 'contact'" v-model:contact-id="ownerId" />
      <TaskPicker v-else v-model:task-id="ownerId" />
    </div>
  </div>
</template>
