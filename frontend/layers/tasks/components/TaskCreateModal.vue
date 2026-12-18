<script setup lang="ts">
/**
 * TaskCreateModal — create a task from a modal, without leaving the page.
 *
 * Follows `ProjectCreateModal` / `ContactCreateModal`: reset on `@enter`, inline
 * errors re-validated on change once submitted, a locked-owner banner in place
 * of a picker, and a submit that KEEPS THE DRAFT on failure, toasts and emits on
 * success, and never navigates — the opener refreshes its own roster.
 *
 * Unlike `ProjectCreateModal`, this is NOT a duplicate of a page form: there is
 * no `/tasks/new`, so this is the only task create surface in the app. If a
 * create page is ever added, the mirroring obligation starts then — it does not
 * exist today.
 *
 * TWO MODES. Pass EXACTLY ONE owner and it is LOCKED — shown as a read-only
 * banner and forced into the payload, which is how the four embedded panels use
 * it. Pass NONE and the modal is OPEN: `TaskOwnerPicker` asks for the kind and
 * the record instead, which is how `/tasks` uses it.
 *
 * Open mode is why there is no `/tasks/new`. A create page would have to
 * reproduce the same two-step owner choice and would then be a second
 * implementation to keep in step — the obligation `ProjectCreateModal` carries
 * against `ProjectForm.vue` and warns about at its own top. Whichever is supplied is
 * shown as a read-only banner and forced into the payload; the other owner slots
 * are sent null. One modal with several optional owner props rather than one
 * modal per owner kind — the shape `ProjectCreateModal` already uses for partner
 * vs campaign, and what keeps partner and contact from each needing a file.
 *
 * `CreateTaskPayload` types all four owners as required, so none can be
 * forgotten and two cannot be sent by accident.
 *
 * DEFAULTS. `defaultDueAt` / `defaultAssignee` preset the due instant and the
 * assignee (the dashboard calendar's "New task on this day"). They seed
 * `blankForm()` — not the form after it — because `onShow` resets from
 * `blankForm()` on every open. The assignee is a `UserRef`, name included:
 * `UserPicker` shows what `initial` says and never looks the id up.
 */
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import type { CreateTaskPayload, TaskDetail } from '~~/layers/tasks/types/task'
import { useTaskStore } from '~~/layers/tasks/stores/useTaskStore'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import { OWNER_ICONS, type TaskOwnerKind } from '~~/layers/tasks/constants/task-owner'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import type { UserRef } from '~~/layers/identity/types/access'

const props = defineProps<{
  projectId?: string
  projectName?: string
  campaignId?: string
  campaignName?: string
  contactId?: string
  contactName?: string
  partnerId?: string
  partnerName?: string
  /** Preset due instant. Editable. */
  defaultDueAt?: Date
  /** Preset assignee, shown by name. Editable. */
  defaultAssignee?: UserRef
}>()
const emit = defineEmits<{ created: [task: TaskDetail] }>()

const visible = defineModel<boolean>('visible', { default: false })

// Full screen on a phone, confirm pinned to the bottom — see usePhoneSheet.
const { phone, sheet, confirm } = usePhoneSheet()

const task = useTaskStore()
const cat = useCataloguesStore()
const toast = useAppToast()

/** The API's own default when `priority` is omitted. Shown, not hidden. */
const DEFAULT_PRIORITY = 'Medium'

/**
 * Which owner this modal is locked to, with its label and icon. The icon comes
 * from the same kind→presentation map `taskOwner()` uses for the roster's
 * "Related to" cell and the detail page's Related tab — a third consumer of the
 * table, which is what it was factored out for.
 */
const lockedOwner = computed(() => {
  if (props.projectId) {
    return { kind: 'project' as const, id: props.projectId, name: props.projectName || 'this project', icon: OWNER_ICONS.project }
  }
  if (props.campaignId) {
    return { kind: 'campaign' as const, id: props.campaignId, name: props.campaignName || 'this campaign', icon: OWNER_ICONS.campaign }
  }
  if (props.contactId) {
    return { kind: 'contact' as const, id: props.contactId, name: props.contactName || 'this contact', icon: OWNER_ICONS.contact }
  }
  if (props.partnerId) {
    return { kind: 'partner' as const, id: props.partnerId, name: props.partnerName || 'this partner', icon: OWNER_ICONS.partner }
  }
  return null
})

/** No owner supplied — ask for one. */
const isOpen = computed(() => lockedOwner.value === null)

interface FormState {
  /** Open mode only: what the task attaches to. Both are required. */
  ownerKind: TaskOwnerKind | null
  ownerId: string | undefined
  title: string
  description: string
  taskType: string | null
  priority: string | null
  dueAt: Date | null
  assigneeUserId: string | undefined
  tagIds: string[]
}

function blankForm(): FormState {
  return {
    ownerKind: null,
    ownerId: undefined,
    title: '',
    description: '',
    taskType: null,
    priority: DEFAULT_PRIORITY,
    dueAt: props.defaultDueAt ? new Date(props.defaultDueAt) : null,
    assigneeUserId: props.defaultAssignee?.id,
    tagIds: [],
  }
}

const form = reactive<FormState>(blankForm())

type Errors = Record<string, string>
const errors = ref<Errors>({})
const submitted = ref(false)

// A fresh environment has no task types seeded, which would leave a REQUIRED
// select empty and a caller who cannot create one stuck with nothing on screen
// explaining why. Tags need no equivalent — that field is
// optional, so an empty catalogue costs nothing.
const taskTypes = computed(() => cat.options('taskType'))
const hasTaskTypes = computed(() => taskTypes.value.length > 0)
// A catalogue manager is not stuck: the type field creates a missing type for them (the same permission the create
// endpoint enforces), so for them an empty catalogue only changes the hint.
const { hasPermission } = useMyAccess()
const canCreateTaskType = computed(() => hasPermission(srmPerm('catalogues', 'manage')))
const typeBlocked = computed(() => !hasTaskTypes.value && !canCreateTaskType.value)

function validate(): boolean {
  const e: Errors = {}
  if (!form.title.trim()) e.title = 'Title is required'
  else if (form.title.trim().length > 200) e.title = 'Title must be 200 characters or fewer'

  if (form.description.trim().length > 2000)
    e.description = 'Description must be 2000 characters or fewer'

  if (!form.taskType) e.taskType = 'Task type is required'
  if (!form.priority) e.priority = 'Priority is required'
  // A past due date is accepted by the API — deliberately not validated here.
  if (!form.dueAt) e.dueAt = 'Due date and time are required'
  if (!form.assigneeUserId) e.assigneeUserId = 'Assignee is required'

  // Open mode requires an owner. Locked mode cannot be invalid — the owner
  // comes from a prop and is never editable.
  if (isOpen.value) {
    if (!form.ownerKind) e.ownerKind = 'Choose what this task belongs to'
    else if (!form.ownerId) e.ownerId = 'Choose a record'
  }

  errors.value = e
  return Object.keys(e).length === 0
}

watch(form, () => { if (submitted.value) validate() }, { deep: true })

const titleInput = ref()

function onShow() {
  Object.assign(form, blankForm())
  errors.value = {}
  submitted.value = false
  cat.ensureLoaded(['taskType', 'taskPriority', 'tag'])
  nextTick(() => titleInput.value?.inputRef?.focus())
}

function scrollToFirstProblem() {
  document.querySelector('.app-invalid')?.scrollIntoView({ behavior: 'smooth', block: 'center' })
}

/**
 * The owner the payload will carry, from whichever mode is in play. Validation
 * has already ensured open mode has both halves by the time this is read.
 */
const owner = computed<{ kind: TaskOwnerKind | null, id: string | null }>(() =>
  lockedOwner.value
    ? { kind: lockedOwner.value.kind, id: lockedOwner.value.id }
    : { kind: form.ownerKind, id: form.ownerId ?? null },
)

function buildPayload(): CreateTaskPayload {
  return {
    title: form.title.trim(),
    // `toISOString()` on a Date carrying a real time of day. This is why the
    // control captures a time: a date-only value would land on midnight, which
    // east of UTC is already past for most of the working day, and the task
    // would arrive overdue.
    dueAt: form.dueAt!.toISOString(),
    taskTypeId: form.taskType!,
    assigneeUserId: form.assigneeUserId!,
    priority: form.priority!,
    description: form.description.trim() || null,
    // At most one owner, from whichever mode is in play: the locked prop, or
    // the pair the caller chose. `owner` collapses the two so the invariant is
    // enforced once.
    partnerId: owner.value.kind === 'partner' ? owner.value.id : null,
    campaignId: owner.value.kind === 'campaign' ? owner.value.id : null,
    projectId: owner.value.kind === 'project' ? owner.value.id : null,
    contactId: owner.value.kind === 'contact' ? owner.value.id : null,
    tagIds: form.tagIds,
  }
}

async function onSubmit() {
  submitted.value = true
  if (!validate()) {
    await nextTick()
    scrollToFirstProblem()
    return
  }
  const res = await task.create(buildPayload())
  if (!res.isSuccess) return // useApi already surfaced the reason; keep the draft.
  toast.success('Task created', res.data.title)
  emit('created', res.data)
  visible.value = false
}
</script>

<template>
  <UModal
    v-model:open="visible"
    title="New task"
    v-bind="sheet"
    class="sm:max-w-[40rem]"
    :content="keepOpenOnOutsideClick"
    @enter="onShow"
  >
    <template #body>
      <form class="space-y-4" @submit.prevent="onSubmit">
        <!-- The locked owner. A banner, not a picker — the task is born attached.
             Icon comes from the owner kind, so the caller can see WHICH record. -->
        <TaskOwnerPicker
          v-if="isOpen"
          v-model:kind="form.ownerKind"
          v-model:owner-id="form.ownerId"
          :kind-invalid="!!errors.ownerKind"
          :owner-invalid="!!errors.ownerId"
        />

        <div
          v-else-if="lockedOwner"
          class="flex items-center gap-2 border border-primary-200 bg-primary-50 px-3 py-2.5 text-[13px] dark:border-primary-900/50 dark:bg-primary-950/30"
        >
          <UIcon name="i-lucide-lock" class="text-xs text-primary-500 dark:text-primary-400" />
          <span class="text-surface-500 dark:text-surface-400">Linking to</span>
          <UIcon :name="lockedOwner.icon" class="text-xs text-surface-400" />
          <span class="font-semibold text-surface-800 dark:text-surface-200">
            {{ lockedOwner.name }}
          </span>
        </div>

        <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
          <div class="flex flex-col gap-1 md:col-span-2">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Title *</label>
            <UInput
              ref="titleInput"
              v-model="form.title"
              :color="errors.title ? 'error' : undefined"
              :highlight="!!errors.title"
              placeholder="Review partner application"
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
              placeholder="Check the due-diligence pack before the call…"
            />
            <small v-if="errors.description" class="text-rose-500">{{ errors.description }}</small>
          </div>

          <div class="flex flex-col gap-1">
            <!-- No clear button while the field is locked, as on PrimeVue's Select;
                 Nuxt UI would still offer one and clear the locked value. -->
            <CatalogueSelect
              v-model="form.taskType"
              catalogue="taskType"
              noun="task type"
              label="Task type"
              required
              :placeholder="hasTaskTypes ? 'Select type' : (typeBlocked ? 'No task types configured' : 'Type a new task type')"
              :disabled="typeBlocked"
              :invalid="!!errors.taskType"
              :clear="!typeBlocked"
            />
            <!-- Required field: without this a caller who cannot create a type
                 cannot submit and nothing says why. -->
            <small v-if="typeBlocked" class="text-amber-600 dark:text-amber-400">
              No task types have been configured yet. One is required to create a task.
            </small>
            <small v-else-if="!hasTaskTypes && !errors.taskType" class="text-surface-500 dark:text-surface-400">
              No task types yet. Type a name to add one.
            </small>
            <small v-else-if="errors.taskType" class="text-rose-500">{{ errors.taskType }}</small>
          </div>

          <!-- Pre-selected at the API's own default, so the caller SEES what will
               be recorded instead of discovering it afterwards. -->
          <div class="flex flex-col gap-1">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Priority *</label>
            <!-- A menu rather than a plain select so an empty catalogue shows
                 "No available options" instead of an empty box. `.nullable`
                 types the model as `string | null`, which "nothing chosen" is
                 here. -->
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

          <!-- show-time is NOT decoration. A date-only picker serialises to
               midnight; east of UTC that moment has already passed for most of the
               working day, so a task created "due today" would arrive overdue. -->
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

          <!-- `AssigneeUserId` must be an ACTIVE user. UserPicker already lists
               active users only (it calls listUsers without includeInactive), so
               the rule is satisfied without extra work here. -->
          <div class="flex flex-col gap-1">
            <UserPicker
              v-model:user-id="form.assigneeUserId"
              :initial="props.defaultAssignee ?? null"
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
      <UButton v-bind="confirm" label="Create Task" icon="i-lucide-check" :loading="task.loading" @click="onSubmit" />
    </template>
  </UModal>
</template>
