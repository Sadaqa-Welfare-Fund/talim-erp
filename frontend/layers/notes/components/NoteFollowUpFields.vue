<script setup lang="ts">
/**
 * NoteFollowUpFields — the task half of a note write, inside the note modal.
 *
 * A SECOND IMPLEMENTATION of five fields `TaskCreateModal` already has, and that
 * is the decision rather than an oversight. Extracting a shared field group
 * would refactor a working dialog with four callers to serve a consumer whose
 * needs differ on both ends: this one asks for no owner (the server copies the
 * note's), no description (the note IS the description, and the created task
 * stores a link back rather than a copy) and no tags (those belong to the task
 * surface), and it opens with two of the five already answered — the priority the
 * incident flag suggests, and the caller as assignee. `TaskCreateModal` seeds
 * neither, which is the divergence, not an omission: a task written from the task
 * surface has no note to take a priority from and no author to assume.
 *
 * The rule is the repo's own. `note-owner.ts` says of its twin `task-owner.ts`:
 * "NOT shared with it, and not by oversight: `access.ts` states the rule the app
 * chose — each layer owns the shape of the references it reads." Same argument,
 * same answer.
 *
 * WHAT IS NOT ALLOWED TO DIVERGE is the reasoning on the due picker below. The
 * bug it prevents is silent, so the comment travels with the field rather than
 * living in a convention nobody reads.
 *
 * PRESENTATIONAL ONLY. It owns no validation and no prefill logic: the modal
 * holds the state (so collapsing this section cannot unmount and discard it),
 * decides when the incident flag may move the priority, and validates on submit.
 * This renders what it is given and reports what the caller typed.
 */
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import type { NoteFollowUpForm } from '~~/layers/notes/types/note-follow-up-form'

const form = defineModel<NoteFollowUpForm>({ required: true })

const props = withDefaults(
  defineProps<{
    /** Per-field messages, set by the modal after a failed submit. */
    errors?: Record<string, string>
    /**
     * Who the assignee picker opens showing, or null for nobody.
     *
     * Handed down rather than derived, like everything else here: the modal
     * decides that the author is the likely chaser and reads them off `/me`. This
     * only forwards it, because `UserPicker` takes its display from `initial` at
     * mount and ignores an id pushed in later — so the model alone would carry
     * the right value behind a control that looked empty.
     */
    assignee?: { id: string, name: string } | null
  }>(),
  { errors: () => ({}), assignee: null },
)

const cat = useCataloguesStore()

const priorities = computed(() => cat.options('taskPriority'))

const error = (field: string) => props.errors[field]

/**
 * Marks the caller's priority as deliberate.
 *
 * Emitted rather than decided here: the rule it feeds — that the incident flag
 * stops suggesting a priority once one has been chosen — spans this component
 * and the incident checkbox above it, so it belongs to the modal that holds
 * both.
 */
const emit = defineEmits<{ 'priority-chosen': [] }>()
</script>

<template>
  <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
    <div class="flex flex-col gap-1 md:col-span-2">
      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">
        What needs to be done? *
      </label>
      <UInput
        v-model="form.title"
        :color="error('title') ? 'error' : undefined"
        :highlight="!!error('title')"
        placeholder="Chase the signed agreement"
      />
      <small v-if="error('title')" class="text-rose-500">{{ error('title') }}</small>
    </div>

    <div class="flex flex-col gap-1">
      <CatalogueSelect
        v-model="form.taskTypeId"
        catalogue="taskType"
        noun="task type"
        label="Type"
        required
        placeholder="Select type"
        :invalid="!!error('taskTypeId')"
        clear
      />
      <small v-if="error('taskTypeId')" class="text-rose-500">{{ error('taskTypeId') }}</small>
    </div>

    <!-- Prefilled from the incident flag while untouched, and editable. The
         server never derives priority from that flag, so what shows here is what
         gets recorded — which is why overwriting a deliberate choice would make
         this control a lie. -->
    <div class="flex flex-col gap-1">
      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Priority *</label>
      <!-- A menu rather than a plain select so an empty catalogue shows
           "No available options" instead of an empty box. `.nullable` types
           the model as `string | null`, which "nothing chosen" is here.
           `priority-chosen` fires on a user pick only, never on the
           incident-flag prefill. -->
      <USelectMenu
        v-model.nullable="form.priority"
        :items="priorities"
        label-key="name"
        value-key="id"
        placeholder="Select priority"
        :search-input="false"
        :color="!!error('priority') ? 'error' : undefined"
        :highlight="!!error('priority')"
        @update:model-value="emit('priority-chosen')"
      />
      <small v-if="error('priority')" class="text-rose-500">{{ error('priority') }}</small>
    </div>

    <!-- show-time is NOT decoration, and this comment is carried across from
         `TaskCreateModal` deliberately. A date-only picker serialises to
         midnight; east of UTC that moment has already passed for most of the
         working day, so a follow-up entered as "due today" would arrive
         overdue. -->
    <div class="flex flex-col gap-1">
      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Due *</label>
      <AppDatePicker
        v-model="form.dueAt"
        :invalid="!!error('dueAt')"
        show-time
        placeholder="Select date and time"
      />
      <small v-if="error('dueAt')" class="text-rose-500">{{ error('dueAt') }}</small>
    </div>

    <!-- The assignee must be an ACTIVE user. UserPicker already lists only
         those, so the API's rule is satisfied without extra work here.

         Opens on the caller, whom the modal reads off `/me`: they wrote the note,
         so they are the likeliest person to chase it — but the relationship's
         owner often is not, hence editable. `initial` is what the picker takes its
         display from, and it only reads it at mount; the section is `v-if`-ed on
         the follow-up being open, so each opening seeds afresh. -->
    <div class="flex flex-col gap-1">
      <UserPicker
        v-model:user-id="form.assigneeUserId"
        :initial="props.assignee"
        :invalid="!!error('assigneeUserId')"
        label="Assignee"
        required
      />
      <small v-if="error('assigneeUserId')" class="text-rose-500">{{ error('assigneeUserId') }}</small>
    </div>
  </div>
</template>
