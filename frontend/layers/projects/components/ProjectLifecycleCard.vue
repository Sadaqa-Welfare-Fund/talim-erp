<script setup lang="ts">
/**
 * ProjectLifecycleCard — where the project is in its life: one row per step of
 * the main path (Draft → Proposal → Planned → In progress → Completed). A done
 * step says when and by whom; the current one is marked; a rejected or
 * cancelled project fails, with its full reason, on the step after the last one
 * it reached, and the rest read "Not reached". The steps come from
 * `deriveLifecycle`; this only draws them.
 *
 * The CURRENT step is where the project is moved: a manager's status actions
 * and the Pause button sit on it. A paused project instead shows, on that step,
 * a card saying who paused it, when and why, with Resume inside — the card is
 * where the reader learns why it stopped, so it is where they lift the pause.
 * Every part of the provenance is optional; a part nobody recorded drops out
 * rather than leaving a dangling "by".
 *
 * The lifecycle is read again whenever the status moves, so a transition shows
 * up here without a reload. Pause is not a step — it is its own axis.
 *
 * The visual language follows `PartnerOnboardingCard` (segments, nodes,
 * connectors); none of its logic.
 */
import type { ProjectDetail } from '~~/layers/projects/types/project'
import { useProjectLifecycleStore } from '~~/layers/projects/stores/useProjectLifecycleStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { deriveLifecycle, type LifecycleStep, type LifecycleStepKey, type LifecycleStepState } from '~~/layers/projects/utils/project-lifecycle'

const props = defineProps<{ project: ProjectDetail }>()

const store = useProjectLifecycleStore()
const { formatDate } = useAppFormatters()
const { hasPermission } = useMyAccess()
const headingId = useId()

const canManage = computed(() => hasPermission(srmPerm('projects', 'manage')))

const pausedLine = computed(() => {
  const p = props.project
  return ['Paused', p.pausedOnUtc ? formatDate(p.pausedOnUtc) : null, p.pausedBy ? `by ${p.pausedBy.name}` : null]
    .filter(Boolean)
    .join(' ')
})

// Two sources, compared one by one: a new project object with the same id and
// status (a pause, a tag edit) must not read the lifecycle again.
watch(
  [() => props.project.id, () => props.project.status?.id],
  ([id]) => store.fetch(id),
  { immediate: true },
)

const steps = computed(() => deriveLifecycle(props.project.status?.id, store.lifecycle))
const ended = computed(() => steps.value.some((s) => s.state === 'failed'))
const reached = computed(() => steps.value.filter((s) => s.state === 'done' || s.state === 'current').length)

const TITLE: Record<LifecycleStepKey, string> = {
  Draft: 'Draft',
  Proposal: 'Proposal',
  Planned: 'Planned',
  InProgress: 'In progress',
  Completed: 'Completed',
}

/** The act that entered each step, for its "Submitted 10-02-2026 · Amina" line. */
const VERB: Record<LifecycleStepKey, string> = {
  Draft: 'Created',
  Proposal: 'Submitted',
  Planned: 'Approved',
  InProgress: 'Started',
  Completed: 'Completed',
}

const TAG: Record<LifecycleStepState, string> = {
  done: 'Done',
  current: 'Now',
  failed: 'Closed',
  notReached: 'Not reached',
  upcoming: 'Pending',
}

const tag = (s: LifecycleStep) => (s.state === 'current' && props.project.isPaused ? 'Paused' : TAG[s.state])
const title = (s: LifecycleStep) => s.outcome ?? TITLE[s.key]

function meta(s: LifecycleStep): string | null {
  if (!s.at) return null
  const verb = s.outcome ?? VERB[s.key]
  return [`${verb} ${formatDate(s.at)}`, s.actor?.name].filter(Boolean).join(' · ')
}

const NODE: Record<LifecycleStepState, string> = {
  done: 'border-emerald-500 bg-emerald-500 text-white',
  current: 'border-2 border-amber-500 bg-amber-50 text-amber-700 dark:bg-amber-950/40 dark:text-amber-300',
  failed: 'border-red-600 bg-red-600 text-white',
  notReached: 'border-dashed border-surface-300 bg-surface-0 text-surface-400 dark:border-surface-600 dark:bg-surface-800',
  upcoming: 'border-surface-300 bg-surface-0 text-surface-400 dark:border-surface-600 dark:bg-surface-800',
}

const SEGMENT: Record<LifecycleStepState, string> = {
  done: 'bg-emerald-500',
  current: 'bg-amber-500',
  failed: 'bg-red-600',
  notReached: 'bg-surface-200 dark:bg-surface-700',
  upcoming: 'bg-surface-200 dark:bg-surface-700',
}

const TAG_TEXT: Record<LifecycleStepState, string> = {
  done: 'text-emerald-600 dark:text-emerald-400',
  current: 'text-amber-600 dark:text-amber-400',
  failed: 'text-red-600 dark:text-red-400',
  notReached: 'text-surface-400',
  upcoming: 'text-surface-400',
}

const muted = (s: LifecycleStep) => s.state === 'upcoming' || s.state === 'notReached'
</script>

<template>
  <section :aria-labelledby="headingId" data-test="project-lifecycle">
    <div class="flex items-center justify-between gap-3">
      <h3 :id="headingId" class="flex items-center gap-2 text-2xs font-semibold uppercase tracking-wide text-surface-400">
        <UIcon name="i-lucide-route" aria-hidden="true" />
        Lifecycle
      </h3>
      <span class="text-xs font-semibold tabular-nums text-surface-500">
        {{ ended ? 'Closed' : `${reached} of ${steps.length}` }}
      </span>
    </div>

    <!-- Progress, one segment per step. -->
    <div class="mt-3 flex gap-1" aria-hidden="true">
      <span v-for="s in steps" :key="s.key" class="h-1 flex-1" :class="SEGMENT[s.state]" />
    </div>

    <ol class="mt-4">
      <li
        v-for="(s, i) in steps"
        :key="s.key"
        class="flex gap-3"
        :data-step="s.key"
        :data-state="s.state"
        :aria-current="s.state === 'current' ? 'step' : undefined"
      >
        <div class="flex flex-col items-center">
          <span class="flex size-6 shrink-0 items-center justify-center border text-2xs font-bold" :class="NODE[s.state]">
            <UIcon v-if="s.state === 'done'" name="i-lucide-check" class="text-xs" aria-hidden="true" />
            <UIcon v-else-if="s.state === 'failed'" name="i-lucide-x" class="text-xs" aria-hidden="true" />
            <template v-else>{{ i + 1 }}</template>
          </span>
          <span
            v-if="i < steps.length - 1"
            class="my-1 w-0.5 flex-1"
            :class="s.state === 'done' ? 'bg-emerald-500' : 'bg-surface-200 dark:bg-surface-700'"
          />
        </div>

        <div class="min-w-0 flex-1 pb-4">
          <div class="flex items-baseline justify-between gap-2">
            <p
              class="text-sm font-semibold"
              :class="s.state === 'failed'
                ? 'text-red-700 dark:text-red-400'
                : muted(s) ? 'text-surface-500 dark:text-surface-400' : 'text-surface-900 dark:text-surface-50'"
            >
              {{ title(s) }}
            </p>
            <span class="whitespace-nowrap text-xs font-semibold" :class="TAG_TEXT[s.state]">{{ tag(s) }}</span>
          </div>
          <p v-if="meta(s)" class="mt-0.5 text-xs text-surface-500 dark:text-surface-400">{{ meta(s) }}</p>
          <p v-if="s.reason" class="mt-1 whitespace-pre-line text-[13px] leading-relaxed text-red-900 dark:text-red-200">
            {{ s.reason }}
          </p>

          <template v-if="s.state === 'current'">
            <!-- A page state, not just a chip: the text is the accessible signal. -->
            <div
              v-if="project.isPaused"
              data-test="pause-card"
              role="status"
              class="mt-2 flex flex-col gap-2 border border-amber-200 bg-amber-50 p-3 text-[13px] dark:border-amber-900/50 dark:bg-amber-950/30"
            >
              <p class="flex items-center gap-2 font-semibold text-amber-800 dark:text-amber-300">
                <UIcon name="i-lucide-circle-pause" class="text-sm" aria-hidden="true" />
                <span>{{ pausedLine }}</span>
              </p>
              <p v-if="project.pauseReason" class="whitespace-pre-line text-amber-900/80 dark:text-amber-200/80">
                {{ project.pauseReason }}
              </p>
              <div v-if="canManage">
                <ProjectPauseActions :project="project" />
              </div>
            </div>

            <div v-if="canManage" data-test="lifecycle-actions" class="mt-2 flex flex-wrap items-center gap-2">
              <ProjectStatusActions :project="project" />
              <ProjectPauseActions v-if="!project.isPaused" :project="project" />
            </div>
          </template>
        </div>
      </li>
    </ol>
  </section>
</template>
