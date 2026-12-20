<script setup lang="ts">
import { usePartnersStore } from '~~/layers/partners/stores/usePartnersStore'
import type { PartnerListItem } from '~~/layers/partners/types/partner'
import { isUsableForNewProjects, riskTone, statusTone } from '~~/layers/partners/constants/partner-status'
import type { Tone } from '~~/layers/partners/constants/partner-status'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { srmReadGuard } from '~~/layers/shared/composables/useSrmAccess'
import type { CatalogueKey } from '~~/layers/shared/types/catalogue'
import { entity } from '~~/layers/shared/theme/tokens'
import type { AppDataTableColumn } from '~~/layers/shared/components/AppDataTable.vue'

definePageMeta({
  title: 'Partners',
  subtitle: 'Implementation partners and their profiles',
  layout: 'dashboard',
  middleware: srmReadGuard('partners'),
})

const { hasPermission } = useMyAccess()

const partners = usePartnersStore()
const cat = useCataloguesStore()

/**
 * BELOW `md` THE PAGE TAKES ITS PHONE SHAPE: the figures scroll sideways, the
 * bar keeps the search and one Filters button (`PartnerFiltersSheet`, Status
 * included), and the table gives way to a two-column list — Partner and the
 * journey — that grows with Load more instead of paging.
 */
const phone = useMediaQuery('(max-width: 767.98px)')

// Independent requests: the statistics endpoint takes no parameters, so it
// neither waits for the list nor is constrained by it.
// A filter in the URL wins over the store's defaults, so a dashboard figure or
// a pasted link opens the list already narrowed. Hydrate BEFORE the first fetch.
onMounted(() => {
  partners.hydrateFromQuery(useRoute().query)
  // Load more grows from the top: a page number left by the desktop table
  // would start the phone list in the middle.
  if (phone.value) partners.pageNumber = 1
  partners.fetch()
  partners.fetchStatistics()
  // Status for the bar; risk and type name the chips. The rest load inside
  // PartnerFilters on demand.
  cat.ensureLoaded(['partnerStatus', 'riskLevel', 'partnerType'])
})

/**
 * The FIRST card is the module's own total, and its icon carries the MODULE's
 * colour (`accent`, from the `entity` palette) rather than a semantic tone —
 * every list page names its own total in the hue the chips and the detail
 * header already use for it. The rest of the strip stays semantic: `tone`
 * inks the figure only for act-on-me counts.
 *
 * "ALL Partners", not "Total Partners": the endpoint counts the whole portfolio
 * and ignores every filter, so this figure and the table's total answer
 * different questions and will differ whenever a filter is on.
 *
 * THE STRIP IS THE ONLY SURFACE. The endpoint publishes far more — four
 * partitions and two tallies — and the page shows none of it: the three scalars
 * plus the two risk levels that carry an obligation. A partner who is High or
 * Critical is work someone owes; a partner who is Medium is a fact. Counting the
 * whole risk axis here would print two figures nobody acts on beside two that
 * demand action.
 *
 * The tiles this replaces were not merely stale: they named "Under Review" and
 * "Prospective", statuses `PartnerStatus` has never had (Draft, Active,
 * Suspended, Archived). Nothing from that strip was worth carrying over.
 */
/**
 * Explicitly annotated rather than `as const satisfies`. That idiom gives each
 * element its own literal type, so on a HETEROGENEOUS array — one card with
 * `accent`, the rest with `tone` — the union has neither property on every
 * member and `stat.tone` stops compiling. One shared type with both optional is
 * what the template actually needs.
 */
type StatCard = { label: string, value: number, icon: string, tone?: Tone, accent?: string }

/**
 * `byRiskLevel` is a CLOSED axis: the endpoint sends all five members, zeros
 * included, so a lookup miss means the enum gained a member — not that the count
 * is zero. `?? 0` is the render fallback for that case, and the tile then simply
 * reads 0 rather than breaking the strip.
 */
function riskCount(id: string): number {
  return partners.statistics?.byRiskLevel.find((b) => b.id === id)?.count ?? 0
}

const stats = computed<StatCard[]>(() => {
  const s = partners.statistics
  return [
    { label: 'All Partners', value: s?.total ?? 0, icon: 'i-lucide-building-2', accent: entity.partner },
    // "Approved" alone, not "Approved for New Projects": the long label wrapped
    // to three lines in a six-tile row. Safe to shorten only because nothing on
    // this page shows due diligence — `byDueDiligenceStatus[Approved]` is a
    // DIFFERENT number (the gate has its own revoke), and if that axis ever
    // lands on this page both labels have to say which approval they mean.
    { label: 'Approved', value: s?.approvedForNewProjects ?? 0, icon: 'i-lucide-badge-check', tone: 'success' },
    { label: 'MoU Signed', value: s?.mouSigned ?? 0, icon: 'i-lucide-file-check', tone: 'info' },
    // "WITH Red Flags", never "Red Flags": this counts PARTNERS holding at least
    // one flag. A bare "Red Flags" would read as a count of flags, which is the
    // `withRedFlag` tally — a different quantity that coincides by accident.
    { label: 'With Red Flags', value: s?.flagged ?? 0, icon: 'i-lucide-flag', tone: 'danger' },
    // Tones come from the same registry the risk CHIPS use, which puts High and
    // Critical both at `danger`. Deliberately not softened to warn/danger to
    // rank them: a tile saying "High Risk" in amber while the table's chip for
    // the same partner is red would teach two severities for one value. The
    // icons carry the ranking instead.
    {
      label: 'High Risk',
      value: riskCount('High'),
      icon: 'i-lucide-triangle-alert',
      tone: riskTone('High'),
    },
    {
      label: 'Critical Risk',
      value: riskCount('Critical'),
      icon: 'i-lucide-circle-alert',
      tone: riskTone('Critical'),
    },
  ]
})

/**
 * Skeletons cover the placeholder zeros, and KEEP covering them if the first
 * load failed — "0 partners" is exactly the wrong thing to assert on the tile a
 * reader checks to ask whether the portfolio is empty. A LATER failure is
 * different: those counts are real, so they stay on screen.
 */
const statsPending = computed(() => partners.statisticsLoading || partners.statistics === null)

// ── Search (debounced) ──────────────────────────────────────────────────────
// The store holds the term; typing shouldn't fire a request per keystroke.
let searchTimer: ReturnType<typeof setTimeout> | undefined
function onSearch(value: string) {
  partners.search = value
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => partners.applyFilters(), 300)
}
onBeforeUnmount(() => clearTimeout(searchTimer))

// Status fires immediately (discrete, low frequency).
function onStatusChange() {
  partners.applyFilters()
}

// ── Active-filter chips — everything set in the popover. Status shows its own
// value in the bar, so a chip for it would be noise. One chip PER VALUE so the
// AND intersection is visible; the group label prefixes only the first of a group.
interface FilterChip {
  key: string
  prefix?: string
  label: string
  remove: () => void
}

function catalogueChips(
  group: string,
  type: CatalogueKey,
  ids: string[],
  drop: (id: string) => void,
): FilterChip[] {
  return ids.map((id, i) => ({
    key: `${group}:${id}`,
    prefix: i === 0 ? group : undefined,
    label: cat.resolve(type, id),
    remove: () => drop(id),
  }))
}

function dropFrom(list: string[], id: string) {
  return list.filter((x) => x !== id)
}

const chips = computed<FilterChip[]>(() => {
  const out: FilterChip[] = []
  if (partners.riskLevel != null) {
    out.push({
      key: 'risk',
      prefix: 'Risk',
      label: cat.resolve('riskLevel', partners.riskLevel),
      remove: () => { partners.riskLevel = null; partners.applyFilters() },
    })
  }
  if (partners.partnerTypeId != null) {
    out.push({
      key: 'type',
      prefix: 'Type',
      label: cat.resolve('partnerType', partners.partnerTypeId),
      remove: () => { partners.partnerTypeId = null; partners.applyFilters() },
    })
  }
  if (partners.mouSigned !== undefined) {
    out.push({
      key: 'mou',
      prefix: 'MoU',
      label: partners.mouSigned ? 'Yes' : 'No',
      remove: () => { partners.mouSigned = undefined; partners.applyFilters() },
    })
  }
  out.push(...catalogueChips('Country', 'country', partners.countryIds, (id) => {
    partners.countryIds = dropFrom(partners.countryIds, id); partners.applyFilters()
  }))
  out.push(...catalogueChips('Language', 'language', partners.languageIds, (id) => {
    partners.languageIds = dropFrom(partners.languageIds, id); partners.applyFilters()
  }))
  out.push(...catalogueChips('Served area', 'programArea', partners.servedProgramAreaIds, (id) => {
    partners.servedProgramAreaIds = dropFrom(partners.servedProgramAreaIds, id); partners.applyFilters()
  }))
  out.push(...catalogueChips('Judged area', 'programArea', partners.judgedProgramAreaIds, (id) => {
    partners.judgedProgramAreaIds = dropFrom(partners.judgedProgramAreaIds, id); partners.applyFilters()
  }))
  out.push(...catalogueChips('Red flag', 'redFlag', partners.redFlagIds, (id) => {
    partners.redFlagIds = dropFrom(partners.redFlagIds, id); partners.applyFilters()
  }))
  out.push(...catalogueChips('Tag', 'tag', partners.tagIds, (id) => {
    partners.tagIds = dropFrom(partners.tagIds, id); partners.applyFilters()
  }))
  return out
})

// ── Pagination — preserve filters, one-based store ↔ zero-based control. ─────
const MIN_PAGE_SIZE = 10
const rowsPerPageOptions = [MIN_PAGE_SIZE, 20, 50]

function onPage(e: { page: number, rows: number }) {
  partners.setPage({ pageNumber: e.page + 1, pageSize: e.rows })
}

/**
 * FOUR COLUMNS AND A CHEVRON. The onboarding journey says how far a partner has
 * come; Status says what it is now and whether a project can use it today —
 * "Ready for projects" (Active and approved, the rule `isUsableForNewProjects`
 * holds) or "Potential partner". Risk and score stay one click away on the partner.
 */
const columns: AppDataTableColumn[] = [
  { key: 'partner', header: 'Partner' },
  { key: 'country', header: 'Country' },
  { key: 'status', header: 'Status' },
  { key: 'onboarding', header: 'Onboarding', class: 'w-56' },
  { key: 'open', header: '', class: 'w-10' },
]

/** The whole row opens the partner, not only its name. */
function openPartner(row: PartnerListItem) {
  return navigateTo(`/partners/${row.id}`)
}
</script>

<template>
  <section>
    <!-- A phone scrolls the figures sideways, one snap per tile, bleeding to
         the screen edge so the next tile peeks in and says there is more. -->
    <div
      data-testid="partners-stats"
      :data-layout="phone ? 'carousel' : 'grid'"
      :role="phone ? 'region' : undefined"
      :aria-label="phone ? 'Portfolio figures' : undefined"
      class="mb-6"
      :class="phone
        ? '-mx-4 flex snap-x snap-mandatory gap-2 overflow-x-auto px-4 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden'
        : 'grid grid-cols-2 gap-4 md:grid-cols-3 xl:grid-cols-6'"
    >
      <AppStatCard
        v-for="stat in stats"
        :key="stat.label"
        :label="stat.label"
        :value="stat.value"
        :icon="stat.icon"
        :tone="stat.tone"
        :accent="stat.accent"
        :loading="statsPending"
        :failed="!!partners.statisticsError"
        variant="vertical"
        :class="phone ? 'w-36 shrink-0 snap-start' : undefined"
      />
    </div>

    <!-- New partner: a labelled button over the list, or on a phone the "+"
         in the green topbar, as the design draws it. -->
    <AppActionBar v-if="hasPermission(srmPerm('partners', 'manage'))" v-slot="{ docked }" dock="app-topbar-actions">
      <UButton
        v-if="docked"
        icon="i-lucide-plus"
        aria-label="New partner"
        size="lg"
        class="topbar-action"
        @click="navigateTo('/partners/new')"
      />
      <div v-else class="mb-6 flex justify-end">
        <UButton label="New Partner" icon="i-lucide-plus" @click="navigateTo('/partners/new')" />
      </div>
    </AppActionBar>

    <AppCard flush>
      <!-- THE BAR HOLDS THE SEARCH AND ONE FILTER. Everything else — risk,
           type, MoU, the catalogues and the order — sits in the popover, and
           the chip row below shows what it holds. -->
      <AppFilterBar
        data-testid="partners-filter-bar"
        :search="partners.search"
        search-placeholder="Search by name…"
        :has-active-filters="partners.hasActiveFilters"
        :search-size="phone ? 'xl' : 'sm'"
        @update:search="onSearch"
        @reset="partners.resetFilters()"
      >
        <PartnerFiltersSheet v-if="phone" />
        <template v-else>
        <USelectMenu
          v-model="partners.status"
          :items="cat.options('partnerStatus')"
          label-key="name"
          value-key="id"
          placeholder="Status"
          size="sm"
          clear
          :search-input="false"
          class="w-40"
          @update:model-value="onStatusChange"
        />
        <div class="ml-auto">
          <PartnerFilters />
        </div>
        </template>
      </AppFilterBar>

      <!-- Active popover-filter chips. Each value is its own chip, so two
           countries read as two chips — the AND intersection made visible. -->
      <div
        v-if="chips.length && !phone"
        data-testid="partners-filter-chips"
        class="flex flex-wrap items-center gap-1.5 border-b border-surface-100 px-4 py-2.5 dark:border-surface-700"
      >
        <span
          v-for="chip in chips"
          :key="chip.key"
          class="inline-flex items-center gap-1 bg-surface-100 py-0.5 pl-2 pr-1 text-2xs font-medium text-surface-600 dark:bg-surface-800 dark:text-surface-300"
        >
          <span v-if="chip.prefix" class="text-surface-400">{{ chip.prefix }}:</span>
          {{ chip.label }}
          <button
            type="button"
            class="flex h-3.5 w-3.5 items-center justify-center text-surface-400 hover:bg-surface-200 hover:text-surface-600 dark:hover:bg-surface-700 dark:hover:text-surface-200"
            :aria-label="`Remove ${chip.label}`"
            @click="chip.remove"
          >
            <UIcon name="i-lucide-x" class="text-[9px]" />
          </button>
        </span>
      </div>

      <!-- `flush`: AppCard is the single card, so the table drops its own
           border and radius and sits seamless within it. -->
      <!-- PHONE: two columns, the whole row a link, Load more instead of pages. -->
      <template v-if="phone">
        <div v-if="!partners.items.length" class="py-2">
          <div v-if="partners.loading" class="flex flex-col" aria-busy="true">
            <USkeleton v-for="n in 6" :key="n" class="mx-4 my-3 h-11" />
          </div>
          <PartnersListEmpty v-else />
        </div>
        <template v-else>
          <div
            aria-hidden="true"
            class="grid grid-cols-[minmax(0,1fr)_8.25rem] gap-x-3.5 border-b border-surface-200 px-4 py-2 text-2xs font-semibold uppercase tracking-widest text-surface-400 dark:border-surface-700"
          >
            <span>Partner</span>
            <span>Onboarding</span>
          </div>
          <ul>
            <li v-for="p in partners.items" :key="p.id">
              <NuxtLink
                :to="`/partners/${p.id}`"
                data-testid="partners-phone-row"
                :aria-label="`Open ${p.name}`"
                class="grid min-h-17 grid-cols-[minmax(0,1fr)_8.25rem] items-center gap-x-3.5 border-b border-surface-100 px-4 py-2.5 active:bg-primary-50 focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-primary-600 dark:border-surface-800 dark:active:bg-primary-950"
              >
                <span class="flex min-w-0 flex-col">
                  <span class="truncate text-[15px] font-semibold text-surface-900 dark:text-surface-50">{{ p.name }}</span>
                  <span class="flex min-w-0 items-center gap-1 text-xs text-surface-500 dark:text-surface-400">
                    <UIcon
                      name="i-lucide-map-pin"
                      data-test="partner-location-icon"
                      class="size-3 shrink-0 text-surface-400"
                      aria-hidden="true"
                    />
                    <span class="truncate">{{ [p.address?.country?.name, p.partnerType?.name].filter(Boolean).join(' · ') }}</span>
                  </span>
                </span>
                <PartnerOnboardingMini :partner="p" />
              </NuxtLink>
            </li>
          </ul>
          <div class="flex flex-col items-center gap-2 px-4 py-4">
            <UButton
              v-if="partners.hasMore"
              data-testid="partners-load-more"
              color="neutral"
              variant="outline"
              size="lg"
              block
              label="Load more"
              :loading="partners.loadingMore"
              @click="partners.loadMore()"
            />
            <span data-testid="partners-phone-count" class="text-xs tabular-nums text-surface-500 dark:text-surface-400">
              Showing {{ partners.items.length }} of {{ partners.totalCount }} partners
            </span>
          </div>
        </template>
      </template>

      <AppDataTable
        v-else
        :value="partners.items"
        :loading="partners.loading"
        lazy
        :paginator="partners.totalCount > MIN_PAGE_SIZE"
        :total-records="partners.totalCount"
        :rows="partners.pageSize"
        :rows-per-page-options="rowsPerPageOptions"
        data-key="id"
        variant="flush"
        :columns="columns"
        row-hover
        @page="onPage"
        @row-click="openPartner($event.data as PartnerListItem)"
      >
        <template #empty>
          <PartnersListEmpty />
        </template>

        <template #partner-cell="{ row: data }: { row: PartnerListItem }">
          <div class="flex items-center gap-3">
            <div
              aria-hidden="true"
              class="flex size-8 shrink-0 items-center justify-center bg-primary-500/10 text-xs font-bold text-primary-600 dark:text-primary-400"
            >
              {{ data.name.charAt(0) }}
            </div>
            <div class="min-w-0">
              <!-- Still a real link: keyboard focus, middle-click and copy-link
                   keep working. The row click is the pointer shortcut. -->
              <NuxtLink
                :to="`/partners/${data.id}`"
                class="block truncate text-sm font-semibold text-surface-900 hover:underline dark:text-surface-50"
                @click.stop
              >
                {{ data.name }}
              </NuxtLink>
              <p class="truncate text-xs text-surface-500 dark:text-surface-400">{{ data.partnerType.name }}</p>
            </div>
          </div>
        </template>

        <template #country-cell="{ row: data }: { row: PartnerListItem }">
          <div class="flex min-w-0 items-start gap-1.5">
            <UIcon
              name="i-lucide-map-pin"
              data-test="partner-location-icon"
              class="mt-0.5 size-3.5 shrink-0 text-surface-400"
              aria-hidden="true"
            />
            <div class="min-w-0">
              <p class="truncate text-[13px] font-medium text-surface-700 dark:text-surface-200">
                {{ data.address?.country?.name ?? '—' }}
              </p>
              <p v-if="data.address?.city?.name" class="truncate text-xs text-surface-500 dark:text-surface-400">
                {{ data.address.city.name }}
              </p>
            </div>
          </div>
        </template>

        <template #status-cell="{ row: data }: { row: PartnerListItem }">
          <div data-testid="partner-status-cell" class="flex flex-wrap items-center gap-1.5">
            <AppStatusChip :tone="statusTone(data.status.id)" :label="data.status.name" />
            <AppStatusChip
              v-if="isUsableForNewProjects(data)"
              tone="success"
              icon="i-lucide-circle-check"
              label="Ready for projects"
            />
            <AppStatusChip v-else icon="i-lucide-hourglass" label="Potential partner" />
          </div>
        </template>

        <template #onboarding-cell="{ row: data }: { row: PartnerListItem }">
          <PartnerOnboardingMini :partner="data" />
        </template>

        <template #open-cell>
          <UIcon name="i-lucide-chevron-right" class="block text-base text-surface-400" />
        </template>
      </AppDataTable>
    </AppCard>
  </section>
</template>
