<script setup lang="ts">
/**
 * ProjectPauseActions — the pause/resume control in the project detail action
 * row, on the HEALTH axis (orthogonal to status).
 *
 * Exactly one action exists at any moment, derived from `isPaused`, so this is
 * one button rather than a menu: a paused project offers Resume (applied
 * directly — the backend ignores a reason on resume), and a running one in a
 * pausable status offers Pause with an optional reason, offered in an anchored
 * Popover as the approval control does. Outside the pausable band, a running
 * project shows nothing — pausing there is illegal.
 */
import type { ProjectDetail } from '~~/layers/projects/types/project'
import { isPausable } from '~~/layers/projects/constants/project-status'
import { useProjectStore } from '~~/layers/projects/stores/useProjectStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ project: ProjectDetail }>()

const { hasPermission } = useMyAccess()
const toast = useAppToast()
const store = useProjectStore()

const canManage = computed(() => hasPermission(srmPerm('projects', 'manage')))

// Resume is always available while paused; Pause only within the pausable band.
const mode = computed<'resume' | 'pause' | null>(() => {
  if (props.project.isPaused) return 'resume'
  if (isPausable(props.project.status?.id ?? '')) return 'pause'
  return null
})

const reasonOpen = ref(false)
const reason = ref('')
const pending = ref(false)

/**
 * The button is the popover's trigger, so every press asks to open it. Resume
 * applies directly instead; Pause opens the reason Popover, starting clean so a
 * note typed for an earlier attempt can't be sent with this one.
 */
function onOpenChange(open: boolean) {
  if (open && mode.value === 'resume') {
    void apply(false)
    return
  }
  if (open) reason.value = ''
  reasonOpen.value = open
}

async function submitPause() {
  await apply(true, reason.value.trim() || undefined)
  reasonOpen.value = false
}

async function apply(isPaused: boolean, note?: string) {
  if (pending.value) return
  pending.value = true
  try {
    const res = await store.setPause(props.project.id, isPaused, note)
    if (res.isSuccess) toast.success(isPaused ? 'Project paused' : 'Project resumed', props.project.title)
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
        :aria-label="mode === 'resume' ? 'Resume project' : 'Pause project'"
      >
        <UIcon
          :name="pending ? 'i-lucide-loader-circle' : mode === 'resume' ? 'i-lucide-circle-play' : 'i-lucide-circle-pause'"
          class="text-xs"
          :class="{ 'animate-spin': pending }"
        />
        <span>{{ mode === 'resume' ? 'Resume' : 'Pause' }}</span>
      </UButton>

      <template #content>
        <div class="flex w-72 flex-col gap-2">
          <label for="pause-reason" class="text-xs font-semibold text-surface-700 dark:text-surface-300">
            Reason <span class="font-normal text-surface-400">(optional)</span>
          </label>
          <UTextarea
            id="pause-reason"
            v-model="reason"
            :rows="3"
            autoresize
            placeholder="Awaiting partner confirmation"
          />
          <div class="mt-1 flex justify-end gap-2">
            <UButton color="neutral" variant="ghost" label="Cancel" @click="reasonOpen = false" />
            <UButton color="warning" label="Pause" :loading="pending" @click="submitPause" />
          </div>
        </div>
      </template>
    </UPopover>
  </template>
</template>
