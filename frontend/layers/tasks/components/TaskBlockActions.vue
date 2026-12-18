<script setup lang="ts">
/**
 * TaskBlockActions — the block/unblock control in the task detail action row, on
 * the HEALTH axis (orthogonal to status).
 *
 * Exactly one action exists at any moment, derived from `isBlocked`, so this is
 * one button rather than a menu: a blocked task offers Unblock (applied directly
 * — the backend ignores a reason on unblock), and a live unblocked one offers
 * Block with an optional reason in an anchored Popover. Outside the live band
 * (Completed / Cancelled) nothing renders: the backend refuses to block a
 * terminal task.
 *
 * Both directions are IDEMPOTENT server-side — repeating either succeeds,
 * changes nothing, and raises no event — so this control adds no guard of its
 * own beyond the in-flight one.
 */
import type { TaskDetail } from '~~/layers/tasks/types/task'
import { isBlockable } from '~~/layers/tasks/constants/task-status'
import { useTaskStore } from '~~/layers/tasks/stores/useTaskStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ task: TaskDetail }>()

const { hasPermission } = useMyAccess()
const toast = useAppToast()
const store = useTaskStore()

const canManage = computed(() => hasPermission(srmPerm('tasks', 'manage')))

// Unblock is always available while blocked; Block only within the live band.
const mode = computed<'unblock' | 'block' | null>(() => {
  if (props.task.isBlocked) return 'unblock'
  if (isBlockable(props.task.status?.id ?? '')) return 'block'
  return null
})

const reasonOpen = ref(false)
const reason = ref('')
const pending = ref(false)

/**
 * The button is the popover's trigger, so every press asks to open it. Unblock
 * applies directly instead; Block opens the reason Popover, starting clean so a
 * note typed for an earlier attempt can't be sent with this one.
 */
function onOpenChange(open: boolean) {
  if (open && mode.value === 'unblock') {
    void apply(false)
    return
  }
  if (open) reason.value = ''
  reasonOpen.value = open
}

async function submitBlock() {
  await apply(true, reason.value.trim() || undefined)
  reasonOpen.value = false
}

async function apply(isBlocked: boolean, note?: string) {
  if (pending.value) return
  pending.value = true
  try {
    const res = await store.setBlock(props.task.id, isBlocked, note)
    if (res.isSuccess) toast.success(isBlocked ? 'Task blocked' : 'Task unblocked', props.task.title)
  }
  finally {
    pending.value = false
  }
}
</script>

<template>
  <template v-if="canManage && mode">
    <UPopover :open="reasonOpen" @update:open="onOpenChange">
      <UButton
        color="neutral"
        variant="outline"
        :disabled="pending"
        :aria-label="mode === 'unblock' ? 'Unblock task' : 'Block task'"
      >
        <UIcon
          :name="pending ? 'i-lucide-loader-circle' : mode === 'unblock' ? 'i-lucide-lock-open' : 'i-lucide-ban'"
          class="text-xs"
          :class="{ 'animate-spin': pending }"
        />
        <span>{{ mode === 'unblock' ? 'Unblock' : 'Block' }}</span>
      </UButton>

      <template #content>
        <div class="flex w-72 flex-col gap-2">
          <label for="task-block-reason" class="text-xs font-semibold text-surface-700 dark:text-surface-300">
            Reason <span class="font-normal text-surface-400">(optional)</span>
          </label>
          <UTextarea
            id="task-block-reason"
            v-model="reason"
            :rows="3"
            autoresize
            placeholder="Waiting on partner documents"
          />
          <div class="mt-1 flex justify-end gap-2">
            <UButton color="neutral" variant="ghost" label="Cancel" @click="reasonOpen = false" />
            <UButton color="warning" label="Block" :loading="pending" @click="submitBlock" />
          </div>
        </div>
      </template>
    </UPopover>
  </template>
</template>
