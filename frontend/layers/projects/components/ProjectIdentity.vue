<script setup lang="ts">
/**
 * ProjectIdentity — what the project is: icon, code, title, status, Delayed and
 * priority. On a phone it also holds the edit, icon-sized beside the title; on
 * a desktop the edit sits at the page's top right, as on the other detail pages.
 *
 * It heads the profile rail on a desktop and the page on a phone (`compact`).
 * There it also carries the run — the one fact worth seeing from every tab —
 * and the edit shrinks to an icon beside the title.
 *
 * The status actions and the pause are NOT here: they sit on the lifecycle's
 * current step (`ProjectLifecycleCard`), where the move they make is drawn.
 */
import type { ProjectDetail } from '~~/layers/projects/types/project'
import { statusTone, priorityTone } from '~~/layers/projects/constants/project-status'
import { entity } from '~~/layers/shared/theme/tokens'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ project: ProjectDetail, compact?: boolean }>()

const { hasPermission } = useMyAccess()

const canManage = computed(() => hasPermission(srmPerm('projects', 'manage')))
const editTo = computed(() => `/projects/${props.project.id}/edit`)

// The module colour, desaturated while paused — the detail's analog of the
// row-dimming the lists use.
const iconClass = computed(() =>
  props.project.isPaused
    ? 'bg-surface-200 text-surface-500 dark:bg-surface-700 dark:text-surface-400'
    : entity.project,
)
</script>

<template>
  <div>
    <div class="flex items-start gap-3">
      <div
        class="flex shrink-0 items-center justify-center"
        :class="[iconClass, compact ? 'size-12 text-xl' : 'size-14 text-2xl']"
        aria-hidden="true"
      >
        <UIcon name="i-lucide-folder" />
      </div>
      <div class="min-w-0 flex-1">
        <p class="font-mono text-xs text-surface-500 dark:text-surface-400">{{ project.code }}</p>
        <h2 class="mt-0.5 text-lg font-bold leading-tight text-surface-900 dark:text-surface-50">{{ project.title }}</h2>
        <div class="mt-1.5 flex flex-wrap items-center gap-1.5">
          <AppStatusChip v-if="project.status" :tone="statusTone(project.status.id)" :label="project.status.name" />
          <!-- In words, on every tab: the pause card lives on the lifecycle, which
               a phone shows only on Overview, and the dimmed icon is colour alone. -->
          <AppStatusChip v-if="project.isPaused" tone="warn" label="Paused" />
          <AppStatusChip v-if="project.isDelayed" tone="danger" label="Delayed" />
          <AppStatusChip v-if="project.priority" :tone="priorityTone(project.priority.id)" :label="`${project.priority.name} priority`" />
        </div>
      </div>

      <!-- Phone: the edit sits beside the title, icon-sized. -->
      <UButton
        v-if="compact && canManage"
        :to="editTo"
        color="neutral"
        variant="ghost"
        icon="i-lucide-pencil"
        aria-label="Edit project"
        class="shrink-0"
      />
    </div>

    <ProjectRun
      v-if="compact"
      :project="project"
      class="mt-4 border border-surface-200 bg-surface-0 p-3 dark:border-surface-700 dark:bg-surface-800"
    />
  </div>
</template>
