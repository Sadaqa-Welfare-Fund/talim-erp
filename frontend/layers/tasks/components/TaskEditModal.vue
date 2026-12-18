<script setup lang="ts">
/**
 * TaskEditModal — edit the selected task from the tasks pane.
 *
 * `PUT /api/tasks/{id}` is a FULL replace, so every editable field is sent,
 * changed or not: prefilled from the task on `@enter`, posted back whole. The
 * owner is shown as a read-only banner and sent unchanged — the API would accept
 * a different one (that re-targets the task), but this modal does not offer it.
 *
 * Same fields, rules and failure contract as `TaskCreateModal`: inline errors
 * re-validated on change once submitted, and a failed save KEEPS THE DRAFT (the
 * API layer already toasted the reason). Not yet one form with the create — see
 * the `task-edit-modal` change's non-goals.
 *
 * A save tells nobody directly: the store adopts the response into `current`,
 * the pane sees its task replaced and emits `changed`, and the page refreshes the
 * list and the figures from there.
 */
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import type { TaskDetail, UpdateTaskPayload } from '~~/layers/tasks/types/task'
import { useTaskStore } from '~~/layers/tasks/stores/useTaskStore'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import { taskOwner } from '~~/layers/tasks/constants/task-owner'

const props = defineProps<{ task: TaskDetail }>()

const visible = defineModel<boolean>('visible', { default: false })

// Full screen on a phone, confirm pinned to the bottom — see usePhoneSheet.
const { phone, sheet, confirm } = usePhoneSheet()

const store = useTaskStore()
const cat = useCataloguesStore()
const toast = useAppToast()

interface FormState {
  title: string
  description: string
  taskType: string | null
  priority: string | null
  dueAt: Date | null
  assigneeUserId: string | undefined
  tagIds: string[]
}

function fromTask(t: TaskDetail): FormState {
  return {
    title: t.title,
    description: t.description ?? '',
    taskType: t.taskType?.id ?? null,
    priority: t.priority?.id ?? null,
    dueAt: t.dueAt ? new Date(t.dueAt) : null,
    assigneeUserId: t.assignee?.id,
    tagIds: t.tags.map((g) => g.id),
  }
}

const form = reactive<FormState>(fromTask(props.task))
const owner = computed(() => taskOwner(props.task))

type Errors = Record<string, string>
const errors = ref<Errors>({})
const submitted = ref(false)

function validate(): boolean {
  const e: Errors = {}
  if (!form.title.trim()) e.title = 'Title is required'
  else if (form.title.trim().length > 200) e.title = 'Title must be 200 characters or fewer'

  if (form.description.trim().length > 2000)
    e.description = 'Description must be 2000 characters or fewer'

  if (!form.taskType) e.taskType = 'Task type is required'
  if (!form.priority) e.priority = 'Priority is required'
  if (!form.dueAt) e.dueAt = 'Due date and time are required'
  if (!form.assigneeUserId) e.assigneeUserId = 'Assignee is required'

  errors.value = e
  return Object.keys(e).length === 0
}

watch(form, () => { if (submitted.value) validate() }, { deep: true })

function onShow() {
  Object.assign(form, fromTask(props.task))
  errors.value = {}
  submitted.value = false
  cat.ensureLoaded(['taskType', 'taskPriority', 'tag'])
}

function buildPayload(): UpdateTaskPayload {
  const t = props.task
  return {
    title: form.title.trim(),
    dueAt: form.dueAt!.toISOString(),
    taskTypeId: form.taskType!,
    assigneeUserId: form.assigneeUserId!,
    priority: form.priority!,
    description: form.description.trim() || null,
    // The owner the task already has, unchanged. Exactly one is non-null on
    // every task, and the API refuses an update that names none.
    partnerId: t.partner?.id ?? null,
    campaignId: t.campaign?.id ?? null,
    projectId: t.project?.id ?? null,
    contactId: t.contact?.id ?? null,
    tagIds: form.tagIds,
  }
}

async function onSubmit() {
  submitted.value = true
  if (!validate()) {
    await nextTick()
    document.querySelector('.app-invalid')?.scrollIntoView({ behavior: 'smooth', block: 'center' })
    return
  }
  const res = await store.update(props.task.id, buildPayload())
  if (!res.isSuccess) return // useApi already surfaced the reason; keep the draft.
  toast.success('Task updated', res.data.title)
  visible.value = false
}
</script>

<template>
  <UModal
    v-model:open="visible"
    title="Edit task"
    v-bind="sheet"
    class="sm:max-w-[40rem]"
    :content="keepOpenOnOutsideClick"
    @enter="onShow"
  >
    <template #body>
      <form class="space-y-4" @submit.prevent="onSubmit">
        <div
          v-if="owner"
          data-test="task-edit-owner"
          class="flex items-center gap-2 border border-primary-200 bg-primary-50 px-3 py-2.5 text-[13px] dark:border-primary-900/50 dark:bg-primary-950/30"
        >
          <UIcon name="i-lucide-lock" class="text-xs text-primary-500 dark:text-primary-400" />
          <span class="text-surface-500 dark:text-surface-400">Linked to</span>
          <UIcon :name="owner.icon" class="text-xs text-surface-400" />
          <span class="font-semibold text-surface-800 dark:text-surface-200">{{ owner.name }}</span>
        </div>

        <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
          <div class="flex flex-col gap-1 md:col-span-2">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Title *</label>
            <UInput
              v-model="form.title"
              data-test="task-edit-title"
              :color="errors.title ? 'error' : undefined"
              :highlight="!!errors.title"
            />
            <small v-if="errors.title" class="text-rose-500">{{ errors.title }}</small>
          </div>

          <div class="flex flex-col gap-1 md:col-span-2">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Description</label>
            <UTextarea
              v-model="form.description"
              :rows="3"
              autoresize
              :color="errors.description ? 'error' : undefined"
              :highlight="!!errors.description"
            />
            <small v-if="errors.description" class="text-rose-500">{{ errors.description }}</small>
          </div>

          <div class="flex flex-col gap-1">
            <CatalogueSelect
              v-model="form.taskType"
              catalogue="taskType"
              noun="task type"
              label="Task type"
              required
              placeholder="Select type"
              :invalid="!!errors.taskType"
            />
            <small v-if="errors.taskType" class="text-rose-500">{{ errors.taskType }}</small>
          </div>

          <div class="flex flex-col gap-1">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Priority *</label>
            <USelectMenu
              v-model.nullable="form.priority"
              :items="cat.options('taskPriority')"
              label-key="name"
              value-key="id"
              placeholder="Select priority"
              :search-input="false"
              :color="!!errors.priority ? 'error' : undefined"
              :highlight="!!errors.priority"
            />
            <small v-if="errors.priority" class="text-rose-500">{{ errors.priority }}</small>
          </div>

          <!-- show-time: a date-only value lands on midnight; see TaskCreateModal. -->
          <div class="flex flex-col gap-1">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Due *</label>
            <AppDatePicker
              v-model="form.dueAt"
              :invalid="!!errors.dueAt"
              show-time
              placeholder="Select date and time"
            />
            <small v-if="errors.dueAt" class="text-rose-500">{{ errors.dueAt }}</small>
          </div>

          <!-- Seeded with the embedded ref, so the assignee shows by name even
               when inactive or past the loaded directory page. -->
          <div class="flex flex-col gap-1">
            <UserPicker
              v-model:user-id="form.assigneeUserId"
              :initial="task.assignee"
              :invalid="!!errors.assigneeUserId"
              label="Assignee"
              required
            />
            <small v-if="errors.assigneeUserId" class="text-rose-500">{{ errors.assigneeUserId }}</small>
          </div>

          <CatalogueSelect
            v-model="form.tagIds"
            catalogue="tag"
            noun="tag"
            multiple
            label="Tags"
            placeholder="No tags"
            class="md:col-span-2"
          />
        </div>
      </form>
    </template>
    <template #footer>
      <UButton v-if="!phone" color="neutral" variant="ghost" label="Cancel" @click="visible = false" />
      <UButton v-bind="confirm" label="Save changes" icon="i-lucide-check" :loading="store.loading" @click="onSubmit" />
    </template>
  </UModal>
</template>
