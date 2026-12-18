<script setup lang="ts">
/**
 * PartnerOverview — the Overview tab, top to bottom: Footprint, the quick
 * decision summary, Projects, Details and a quiet record footer. The
 * partner analog of `ProjectProfile`, and drawn the same way: one sheet, its
 * sections split by rules.
 *
 * PRESENTATIONAL. The figures and the recent rows come in as `footprint`, which
 * `PartnerDetailTabs` owns — the recent projects' total also badges the
 * Projects tab, so the one request serves both. A `null` figure is one the
 * caller may not read and is left out; a loading one is a skeleton, never a 0.
 *
 * The section is headed "Projects", not "Recent projects": the list endpoint
 * cannot sort by date, so its three rows are the first three by code.
 *
 * Details absorbed what the old header carried (program areas, languages) and
 * the old Overview card (the registered address). Approval, the MoU and the red
 * flags stay on Compliance.
 */
import type { PartnerDetail } from '~~/layers/partners/types/partner'
import type { FootprintCount, PartnerFootprint } from '~~/layers/partners/composables/usePartnerFootprint'
import { entityIcon } from '~~/layers/shared/theme/tokens'

const props = defineProps<{ partner: PartnerDetail, footprint: PartnerFootprint }>()
defineEmits<{ viewProjects: [] }>()

const { formatDate, timeAgo } = useAppFormatters()

const figures = computed(() =>
  ([
    { key: 'delivered', label: 'Projects delivered', value: props.footprint.delivered },
    { key: 'contacts', label: 'Contacts', value: props.footprint.contacts },
    { key: 'openTasks', label: 'Open tasks', value: props.footprint.openTasks },
  ] as { key: string, label: string, value: FootprintCount | null }[])
    .filter((f): f is { key: string, label: string, value: FootprintCount } => f.value !== null),
)

const names = (list: { name: string }[]) => list.map((x) => x.name).join(', ')

/**
 * The address line by line, with the empty parts dropped. City, state and
 * postcode share a line: they are one postal unit.
 */
const addressLines = computed(() => {
  const a = props.partner.address
  if (!a) return []
  const region = [a.city?.name, a.state, a.postalCode].filter(Boolean).join(', ')
  return [a.line1, a.line2, region, a.country?.name].filter(Boolean) as string[]
})

const by = (user: { name: string } | null) => (user?.name ? ` by ${user.name}` : '')
const created = computed(() => `Created ${formatDate(props.partner.createdOnUtc)}${by(props.partner.createdBy)}`)
const edited = computed(() =>
  props.partner.lastModifiedOnUtc
    ? `Last edited ${timeAgo(props.partner.lastModifiedOnUtc)}${by(props.partner.lastModifiedBy)}`
    : 'Not edited since',
)

const label = 'text-2xs font-semibold uppercase tracking-wide text-surface-400'
const dt = 'text-surface-500 dark:text-surface-400'
const dd = 'min-w-0 text-surface-800 dark:text-surface-100'
</script>

<template>
  <div class="flex flex-col divide-y divide-surface-200 dark:divide-surface-700">
    <section v-if="figures.length" data-test="partner-footprint" aria-labelledby="partner-footprint-label" class="py-4 first:pt-0">
      <h3 id="partner-footprint-label" :class="label">Footprint</h3>
      <dl class="mt-3 grid grid-cols-3 gap-4">
        <div v-for="f in figures" :key="f.key" data-test="footprint-figure" class="flex flex-col-reverse gap-1.5">
          <dt class="text-[13px] text-surface-500 dark:text-surface-400">{{ f.label }}</dt>
          <dd class="font-display text-3xl font-semibold leading-none tabular-nums text-surface-900 dark:text-surface-50">
            <USkeleton v-if="f.value.status === 'loading'" data-test="footprint-skeleton" class="h-7 w-10" />
            <template v-else-if="f.value.status === 'ready'">{{ f.value.count.toLocaleString('en-US') }}</template>
            <span v-else class="text-surface-400" title="Couldn't load this figure">—</span>
          </dd>
        </div>
      </dl>
    </section>

    <!-- As is: the judgements, in their own box. -->
    <div class="py-4 first:pt-0">
      <PartnerDecisionSummary :partner="partner" />
    </div>

    <section v-if="footprint.recent" data-test="partner-recent-projects" aria-labelledby="partner-recent-label" class="py-4">
      <div class="flex items-center justify-between gap-3">
        <h3 id="partner-recent-label" :class="label">Projects</h3>
        <UButton
          data-test="recent-projects-view-all"
          color="primary"
          variant="link"
          size="xs"
          class="p-0 text-2xs font-semibold uppercase tracking-wide"
          label="View all"
          @click="$emit('viewProjects')"
        />
      </div>
      <div v-if="footprint.recent.status === 'loading'" class="mt-1 flex flex-col" aria-busy="true">
        <USkeleton v-for="n in 3" :key="n" class="my-2 h-9" />
      </div>
      <p v-else-if="footprint.recent.status === 'failed'" class="py-2 text-[13px] text-surface-400">Couldn't load projects</p>
      <p v-else-if="!footprint.recent.items.length" class="py-2 text-[13px] text-surface-400 dark:text-surface-500">No projects yet</p>
      <div v-else class="mt-1 flex flex-col">
        <NuxtLink
          v-for="p in footprint.recent.items"
          :key="p.id"
          :to="`/projects/${p.id}`"
          class="group flex items-center gap-3 py-2 text-[13px] hover:bg-surface-50 focus-visible:outline-2 focus-visible:outline-primary-600 dark:hover:bg-surface-700/40"
        >
          <span class="flex size-8 shrink-0 items-center justify-center bg-surface-100 text-surface-500 dark:bg-surface-700 dark:text-surface-300" aria-hidden="true">
            <UIcon name="i-lucide-folder" />
          </span>
          <span class="flex min-w-0 flex-1 flex-col">
            <span class="truncate text-2xs text-surface-500 dark:text-surface-400">{{ [p.code, p.status?.name].filter(Boolean).join(' · ') }}</span>
            <span class="truncate font-semibold text-surface-800 dark:text-surface-100">{{ p.title }}</span>
          </span>
          <UIcon name="i-lucide-chevron-right" class="shrink-0 text-surface-400" aria-hidden="true" />
        </NuxtLink>
      </div>
    </section>

    <section data-test="partner-details" aria-labelledby="partner-details-label" class="py-4">
      <h3 id="partner-details-label" :class="label">Details</h3>
      <dl class="mt-2 grid grid-cols-[8.5rem_minmax(0,1fr)] gap-x-3 gap-y-2.5 text-[13px]">
        <dt :class="dt">Type</dt>
        <dd :class="dd">{{ partner.partnerType?.name ?? '—' }}</dd>

        <dt :class="dt">Countries</dt>
        <dd :class="dd">{{ partner.countries.length ? names(partner.countries) : '—' }}</dd>

        <dt :class="dt">Program areas</dt>
        <dd :class="dd">{{ partner.servedProgramAreas.length ? names(partner.servedProgramAreas) : '—' }}</dd>

        <dt :class="dt">Languages</dt>
        <!-- Derived from the active contacts, so an empty set is a fact, stated
             rather than hidden — and the source is named either way. -->
        <dd :class="[dd, !partner.languages.length && 'text-surface-400 dark:text-surface-500']">
          {{ partner.languages.length ? names(partner.languages) : 'No languages recorded' }}
          <span class="text-2xs text-surface-400 dark:text-surface-500">· from contacts</span>
        </dd>

        <dt :class="dt">Registered address</dt>
        <dd :class="dd" class="flex gap-1.5">
          <template v-if="addressLines.length">
            <UIcon name="i-lucide-map-pin" class="mt-0.5 shrink-0 text-xs" :class="entityIcon.partner" aria-hidden="true" />
            <span>
              <span v-for="(line, i) in addressLines" :key="i" data-test="address-line" class="block">{{ line }}</span>
            </span>
          </template>
          <span v-else class="text-surface-400 dark:text-surface-500">No address on file</span>
        </dd>
      </dl>
    </section>

    <p data-test="partner-record" class="flex flex-col gap-0.5 py-4 text-2xs text-surface-400 last:pb-0">
      <span>{{ created }}</span>
      <span>{{ edited }}</span>
    </p>
  </div>
</template>
