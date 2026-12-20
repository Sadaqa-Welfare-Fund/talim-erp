<script setup lang="ts">
/**
 * TaskStatusActions — the "Change Status" control in the task detail action row,
 * on the PROGRESS axis.
 *
 * One button for the whole lifecycle: the backend routes every transition
 * through `PUT /status`, so a popup Menu lists only the moves legal from the
 * current status — and, while BLOCKED, drops the forward moves so only Cancel
 * remains. Start and Complete apply straight away; Cancel captures an optional
 * reason in an anchored Popover, the same reason-capture pattern the block
 * control uses. When nothing is legal, or the user cannot manage tasks, the
 * button is not rendered at all.
 */
import { severityIconClass } from '~~/layers/shared/utils/menu-severity'
import type { TaskDetail } from '~~/layers/tasks/types/task'
import {
  allowedTransitions,
  transitionLabel,
  transitionMeta,
  type TaskStatusCode,
} from '~~/layers/tasks/constants/task-status'
import { useTaskStore } from '~~/layers/tasks/stores/useTaskStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ task: TaskDetail }>()

const { hasPermission } = useMyAccess()
const toast = useAppToast()
const store = useTaskStore()

const from = computed(() => props.task.status?.id ?? '')

const transitions = computed(() =>
  allowedTransitions(from.value, props.task.isBlocked).map((to) => ({
    to,
    label: transitionLabel(to),
    meta: transitionMeta(to),
  })),
)

const canManage = computed(() => hasPermission(srmPerm('tasks', 'manage')))
const interactive = computed(() => canManage.value && transitions.value.length > 0)

// Local, so a background `fetchOne` elsewhere cannot make the button look busy.
const pending = ref(false)

const items = computed(() =>
  transitions.value.map((t) => ({
    label: t.label,
    icon: t.meta.icon,
    ui: { itemLeadingIcon: severityIconClass(t.meta.severity) },
    onSelect: () => start(t.to),
  })),
)

// The reason Popover, anchored to the Change Status button and driven by
// whichever target opened it.
const reasonOpen = ref(false)
const pendingTarget = ref<TaskStatusCode | null>(null)
const reason = ref('')
const dialog = computed(() => {
  const to = pendingTarget.value
  if (!to) return null
  const meta = transitionMeta(to)
  return { to, label: transitionLabel(to), required: meta.reason === 'required' }
})
const canConfirm = computed(() => !dialog.value?.required || reason.value.trim().length > 0)

/** Reason-bearing moves open the Popover; the rest apply directly. */
function start(to: TaskStatusCode) {
  if (transitionMeta(to).reason === 'none') {
    void apply(to)
    return
  }
  reason.value = ''
  pendingTarget.value = to
  // Open once the menu has finished handing back the pointer: the pick that
  // chose this entry is still in flight, and a popover opened inside it would
  // take that same press for a click outside and close on the frame it opened.
  setTimeout(() => { reasonOpen.value = true }, 0)
}

function onReasonOpenChange(open: boolean) {
  reasonOpen.value = open
  if (!open) pendingTarget.value = null
}

/**
 * The menu hands focus back to the Change Status button as it closes, which is
 * a focus move outside the reason popover and would close it. While a reason is
 * pending the popover takes focus instead.
 */
function onMenuCloseAutoFocus(event: Event) {
  if (pendingTarget.value) event.preventDefault()
}

async function confirmReason() {
  const d = dialog.value
  if (!d || !canConfirm.value) return
  await apply(d.to, reason.value.trim() || undefined)
  onReasonOpenChange(false)
}

async function apply(to: TaskStatusCode, note?: string) {
  if (pending.value) return
  const meta = transitionMeta(to)
  pending.value = true
  try {
    const res = await store.changeStatus(props.task.id, to, note)
    // A rejection already toasted the server's reason and resynced the task,
    // which recomputes the menu — nothing more to say here.
    if (res.isSuccess) toast.success(meta.success, props.task.title)
  }
  finally {
    pending.value = false
  }
}
</script>

<template>
  <template v-if="interactive">
    <UPopover :open="reasonOpen" @update:open="onReasonOpenChange">
      <!-- The button anchors the popover but only the menu triggers from it;
           the popover opens from a menu entry. -->
      <template #anchor>
        <span class="inline-flex">
          <UDropdownMenu :items="items" :content="{ align: 'start', onCloseAutoFocus: onMenuCloseAutoFocus }">
            <UButton
              color="neutral"
              variant="outline"
              :disabled="pending"
              aria-label="Change Status"
            >
              <UIcon :name="pending ? 'i-lucide-loader-circle' : 'i-lucide-refresh-cw'" class="text-xs" :class="{ 'animate-spin': pending }" />
              <span>Change Status</span>
              <UIcon name="i-lucide-chevron-down" class="text-[10px] opacity-60" />
            </UButton>
          </UDropdownMenu>
        </span>
      </template>

      <template #content>
        <div v-if="dialog" class="flex w-72 flex-col gap-2">
          <label for="task-status-reason" class="text-xs font-semibold text-surface-700 dark:text-surface-300">
            Reason
            <span class="font-normal text-surface-400">{{ dialog.required ? '(required)' : '(optional)' }}</span>
          </label>
          <UTextarea
            id="task-status-reason"
            v-model="reason"
            :rows="3"
            autoresize
            placeholder="Why is this task being cancelled?"
          />
          <div class="mt-1 flex justify-end gap-2">
            <UButton color="neutral" variant="ghost" label="Cancel" @click="onReasonOpenChange(false)" />
            <UButton
              color="error"
              :label="dialog.label"
              :disabled="!canConfirm"
              :loading="pending"
              @click="confirmReason"
            />
          </div>
        </div>
      </template>
    </UPopover>
  </template>
</template>
