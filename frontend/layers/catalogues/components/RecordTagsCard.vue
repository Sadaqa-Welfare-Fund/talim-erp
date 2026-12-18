<script setup lang="ts">
/**
 * RecordTagsCard — the details rail's Tags section, shared by campaign, contact, partner and project: the record's tags
 * as removable chips, and "+ Tag" opening a popover with the tag picker. Ported from ruma's `CustomerRailTags` +
 * `CustomerTagsEditor`.
 *
 * THE CALLER SAVES. `save(tagIds)` receives the complete new set and goes to that module's tags-only endpoint
 * (`PUT /api/<module>/{id}/tags`) — never the full-replace update, whose resend of the whole record would clear any
 * field its copy got wrong. The card knows nothing of which module it sits in beyond the colour.
 *
 * The picker opens with the current tags picked, so it removes as well as adds, and it is rebuilt on every open so an
 * unsaved pick never comes back. A chip's × saves at once. Without `canManage` the chips are read-only and the add
 * button is not rendered.
 */
import { entity as entityTone } from '~~/layers/shared/theme/tokens'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'

type TagRef = { id: string, name: string }
type SaveResult = { isSuccess: boolean, error?: string }

const props = defineProps<{
  tags: TagRef[]
  canManage: boolean
  /** Module colour for the chips. */
  entity: keyof typeof entityTone
  /** Named in the success toast — the record's title or name. */
  subject?: string
  save: (tagIds: string[]) => Promise<SaveResult>
}>()

const toast = useAppToast()
const cat = useCataloguesStore()

const removing = ref<string | null>(null)

async function remove(tag: TagRef) {
  if (removing.value || pending.value) return
  removing.value = tag.id
  try {
    const res = await props.save(props.tags.filter(t => t.id !== tag.id).map(t => t.id))
    if (res.isSuccess) toast.success('Tag removed', tag.name)
    else toast.error('The tag could not be removed', res.error ?? undefined)
  }
  finally {
    removing.value = null
  }
}

const open = ref(false)
const draft = ref<string[]>([])
const error = ref<string | null>(null)
// Local, so a write elsewhere on the page cannot make this Save look busy.
const pending = ref(false)

const dirty = computed(() => {
  const held = props.tags.map(t => t.id)
  return draft.value.length !== held.length || draft.value.some(id => !held.includes(id))
})

function onOpen(next: boolean) {
  if (next) {
    draft.value = props.tags.map(t => t.id)
    error.value = null
    void cat.ensureLoaded(['tag'])
  }
  open.value = next
}

async function submit() {
  if (pending.value) return
  pending.value = true
  error.value = null
  try {
    const res = await props.save([...draft.value])
    if (res.isSuccess) {
      toast.success('Tags updated', props.subject)
      open.value = false
    }
    else {
      error.value = res.error ?? 'The tags could not be saved.'
    }
  }
  finally {
    pending.value = false
  }
}
</script>

<template>
  <!-- A rail section, not a box of its own: it sits in the profile's divided list beside the other facts. -->
  <section data-test="record-tags" class="py-4">
    <div class="mb-2 flex items-center justify-between gap-2">
      <h3 data-test="tags-title" class="text-2xs font-semibold uppercase tracking-wide text-surface-400">
        Tags · {{ tags.length }}
      </h3>

      <UPopover v-if="canManage" :open="open" @update:open="onOpen">
        <UButton data-test="tags-add" size="xs" icon="i-lucide-plus" label="Tag" />

        <template #content>
          <!-- The actions sit ABOVE the picker: its option list drops down over whatever is below it. -->
          <div class="flex w-80 flex-col gap-3 p-3">
            <div class="flex items-center justify-between gap-2">
              <span class="text-2xs font-semibold uppercase tracking-wider text-surface-400">Edit tags</span>
              <div class="flex gap-2">
                <UButton color="neutral" variant="ghost" size="sm" label="Cancel" @click="onOpen(false)" />
                <UButton size="sm" label="Save" :loading="pending" :disabled="!dirty || pending" @click="submit" />
              </div>
            </div>
            <small v-if="error" role="alert" class="text-rose-500">{{ error }}</small>
            <CatalogueSelect v-model="draft" catalogue="tag" noun="tag" multiple :initial="tags" placeholder="Search tags" />
          </div>
        </template>
      </UPopover>
    </div>

    <div v-if="tags.length" class="flex flex-wrap gap-1.5">
      <span
        v-for="tag in tags"
        :key="tag.id"
        data-test="tag-chip"
        class="inline-flex items-center gap-1 py-0.5 pl-2 text-xs font-medium"
        :class="[entityTone[entity], canManage ? 'pr-1' : 'pr-2']"
      >
        <UIcon name="i-lucide-tag" class="text-2xs" />{{ tag.name }}
        <UButton
          v-if="canManage"
          data-test="tag-remove"
          size="xs"
          color="neutral"
          variant="link"
          icon="i-lucide-x"
          class="p-0.5"
          :loading="removing === tag.id"
          :disabled="!!removing || pending"
          :aria-label="`Remove tag ${tag.name}`"
          @click="remove(tag)"
        />
      </span>
    </div>
    <p v-else data-test="tags-empty" class="text-[13px] italic text-surface-400">
      No tags yet — tag to group and filter
    </p>
    <p class="mt-2.5 text-2xs text-surface-400">Staff-only · drives list filters</p>
  </section>
</template>
