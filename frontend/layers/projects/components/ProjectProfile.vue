<script setup lang="ts">
/**
 * ProjectProfile — the Overview tab: the run, the impact figures, who delivers
 * it, Details, Tags, About and a quiet record line. On a phone (`compact`) the
 * run is left out: it heads the page with the identity instead.
 *
 * Who delivers it and the tags also sit in the desktop rail, under the
 * lifecycle; repeating them here is deliberate, so Overview reads whole.
 *
 * The impact figures are nullable — both are optional on the write and cleared
 * when omitted — so a figure nobody recorded reads as the app's em dash.
 *
 * The record line names dates only. `createdBy` / `lastModifiedBy` are the bare
 * identifiers an interceptor stamps — never a name, so never on screen.
 */
import type { ProjectDetail } from '~~/layers/projects/types/project'
import { entityIcon } from '~~/layers/shared/theme/tokens'

const props = defineProps<{ project: ProjectDetail, compact?: boolean }>()

const { formatDate } = useAppFormatters()

const num = (n: number | null) => (n == null ? '—' : n.toLocaleString('en-US'))

const where = computed(() =>
  [props.project.city?.name, props.project.country?.name].filter(Boolean).join(', ') || '—',
)

const currency = computed(() => {
  const c = props.project.currency
  if (!c) return '—'
  return c.code ? `${c.name} (${c.code})` : c.name
})

const isSet = (iso: string | null) => !!iso && new Date(iso).getFullYear() > 1
const created = computed(() => (isSet(props.project.createdOnUtc) ? formatDate(props.project.createdOnUtc) : null))
const edited = computed(() => (isSet(props.project.lastModifiedOnUtc) ? formatDate(props.project.lastModifiedOnUtc) : null))

const label = 'text-2xs font-semibold uppercase tracking-wide text-surface-400'
</script>

<template>
  <div class="flex flex-col divide-y divide-surface-200 dark:divide-surface-700">
    <section v-if="!compact" aria-labelledby="project-run-label" class="py-4 first:pt-0">
      <h3 id="project-run-label" :class="label">Run</h3>
      <ProjectRun :project="project" class="mt-2" />
    </section>

    <section aria-labelledby="project-impact-label" class="py-4 first:pt-0">
      <h3 id="project-impact-label" :class="label">Impact</h3>
      <dl data-test="project-impact" class="mt-2 grid grid-cols-2 gap-3">
        <div class="flex flex-col-reverse gap-1">
          <dt class="text-xs text-surface-500 dark:text-surface-400">People</dt>
          <dd class="font-display text-2xl font-semibold leading-none tabular-nums text-surface-900 dark:text-surface-50">{{ num(project.beneficiaryCount) }}</dd>
        </div>
        <div class="flex flex-col-reverse gap-1">
          <dt class="text-xs text-surface-500 dark:text-surface-400">Units targeted</dt>
          <dd class="font-display text-2xl font-semibold leading-none tabular-nums text-surface-900 dark:text-surface-50">{{ num(project.targetQty) }}</dd>
        </div>
      </dl>
    </section>

    <ProjectDeliveredBy :project="project" class="py-4" />

    <section aria-labelledby="project-details-label" class="py-4">
      <h3 id="project-details-label" :class="label">Details</h3>
      <dl data-test="project-details" class="mt-2 grid grid-cols-[7rem_1fr] gap-x-3 gap-y-2 text-[13px]">
        <dt class="text-surface-500 dark:text-surface-400">Manager</dt>
        <dd class="text-surface-800 dark:text-surface-100" :class="{ 'text-surface-400 dark:text-surface-500': !project.manager }">
          {{ project.manager?.name ?? 'Not assigned' }}
        </dd>
        <dt class="text-surface-500 dark:text-surface-400">Type</dt>
        <dd class="text-surface-800 dark:text-surface-100">{{ project.projectType?.name ?? '—' }}</dd>
        <dt class="text-surface-500 dark:text-surface-400">Where</dt>
        <dd class="flex items-center gap-1.5 text-surface-800 dark:text-surface-100">
          <UIcon name="i-lucide-map-pin" class="text-2xs" :class="entityIcon.project" aria-hidden="true" />
          {{ where }}
        </dd>
        <dt class="text-surface-500 dark:text-surface-400">Currency</dt>
        <dd class="text-surface-800 dark:text-surface-100">{{ currency }}</dd>
        <dt class="text-surface-500 dark:text-surface-400">Rate to base</dt>
        <dd class="tabular-nums text-surface-800 dark:text-surface-100">{{ project.exchangeRateToBase }}</dd>
      </dl>
    </section>

    <ProjectTags :project="project" />

    <section v-if="project.description" aria-labelledby="project-about-label" class="py-4">
      <h3 id="project-about-label" :class="label">About</h3>
      <p class="mt-2 whitespace-pre-line text-[13px] leading-relaxed text-surface-700 dark:text-surface-300">
        {{ project.description }}
      </p>
    </section>

    <p v-if="created" data-test="project-record" class="flex flex-col gap-0.5 py-4 text-2xs text-surface-400 last:pb-0">
      <span>Created {{ created }}</span>
      <span>{{ edited ? `Last edited ${edited}` : 'Not edited since' }}</span>
    </p>
  </div>
</template>
