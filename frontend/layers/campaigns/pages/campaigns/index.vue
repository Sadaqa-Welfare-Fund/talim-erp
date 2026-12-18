<script setup lang="ts">
import { useCampaignsListStore } from '~~/layers/campaigns/stores/useCampaignsListStore'
import type { CampaignListItem } from '~~/layers/campaigns/types/campaign'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { srmReadGuard } from '~~/layers/shared/composables/useSrmAccess'
import { entity } from '~~/layers/shared/theme/tokens'
import {
  STATUS_OPTIONS,
  fromStatusChoice,
  toStatusChoice,
  type StatusChoice,
} from '~~/layers/campaigns/composables/useCampaignFilterDraft'
import type { AppDataTableColumn } from '~~/layers/shared/components/AppDataTable.vue'

definePageMeta({
  title: 'Campaigns',
  subtitle: 'Fundraising and implementation campaigns',
  layout: 'dashboard',
  middleware: srmReadGuard('campaigns'),
})

const { initials } = useAppFormatters()
const { hasPermission } = useMyAccess()

type Tone = 'primary' | 'success' | 'warn' | 'danger' | 'info' | 'neutral'

// Keyed by the backend CampaignStatus SmartEnum values.
const statusTone: Record<string, Tone> = {
  Draft: 'neutral',
  Planned: 'info',
  Active: 'success',
  Completed: 'primary',
  Archived: 'neutral',
}

/**
 * One shared type with both `tone` and `accent` optional, rather than
 * `as const satisfies` — the array is HETEROGENEOUS (the lead card carries an
 * accent, the rest a tone), and that idiom gives each element its own literal
 * type, leaving neither property on every member. The shape `projects` and
 * `tasks` already use for the same reason.
 */
type StatCard = { label: string, value: number, icon: string, tone?: Tone, accent?: string }

/**
 * `byStatus` is a CLOSED axis: the server fills every member of the enum,
 * zeros included, precisely so a client need not know the status list. A lookup
 * miss therefore means the enum gained a member the client has not seen, not
 * that the count is zero — `?? 0` is the render fallback for that case.
 */
function statusCount(id: string): number {
  return campaigns.statistics?.byStatus.find((b) => b.id === id)?.count ?? 0
}

const stats = computed<StatCard[]>(() => [
  // ⚠ INCLUDES ARCHIVED, and the list below does not — it hides archived unless
  // `includeArchived` is set. The two figures disagree by design: the handler
  // states that statistics counts every status so any narrower total stays
  // derivable by subtraction. Do not "fix" this into agreement with the table.
  { label: 'All Campaigns', value: campaigns.statistics?.total ?? 0, icon: 'i-lucide-megaphone', accent: entity.campaign },
  { label: 'Draft', value: statusCount('Draft'), icon: 'i-lucide-file-pen', tone: statusTone.Draft },
  { label: 'Planned', value: statusCount('Planned'), icon: 'i-lucide-calendar', tone: statusTone.Planned },
  { label: 'Active', value: statusCount('Active'), icon: 'i-lucide-zap', tone: statusTone.Active },
  { label: 'Completed', value: statusCount('Completed'), icon: 'i-lucide-circle-check', tone: statusTone.Completed },
])

/**
 * Skeletons cover the placeholder zeros, and KEEP covering them if the first
 * load failed — "0 campaigns" is exactly the wrong thing to assert on the tile a
 * reader checks to ask whether the module is empty. A LATER failure is
 * different: those figures are real, so they stay on screen.
 */
const statsPending = computed(() => campaigns.statisticsLoading || campaigns.statistics === null)

const campaigns = useCampaignsListStore()

/**
 * BELOW `md` THE PAGE TAKES ITS PHONE SHAPE, as contacts do: the figures
 * scroll sideways, the bar keeps the search and one Filters button
 * (`CampaignFiltersSheet`, Status included), and the table gives way to a list
 * — name, type · manager, status and the run — that grows with Load more.
 */
const phone = useMediaQuery('(max-width: 767.98px)')

/**
 * Status as segments in the bar: All and the four working statuses. Archived
 * stays behind the popover's Include archived switch — the server hides it by
 * default, and one way in is enough.
 */
const statusChoice = computed<StatusChoice>({
  get: () => toStatusChoice(campaigns.status),
  set: (choice) => {
    campaigns.status = fromStatusChoice(choice)
    campaigns.applyFilters()
  },
})

// Independent requests: the statistics endpoint takes no parameters, so it
// neither waits for the list nor is constrained by its filters.
onMounted(() => {
  // Load more grows from the top: a page number left by the desktop table
  // would start the phone list in the middle.
  if (phone.value) campaigns.pageNumber = 1
  campaigns.fetch()
  campaigns.fetchStatistics()
})

// ── Search (debounced) ──────────────────────────────────────────────────────
let searchTimer: ReturnType<typeof setTimeout> | undefined
function onSearch(value: string) {
  campaigns.search = value
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => campaigns.applyFilters(), 300)
}
onBeforeUnmount(() => clearTimeout(searchTimer))

// ── Pagination ──────────────────────────────────────────────────────────────
const MIN_PAGE_SIZE = 10
const rowsPerPageOptions = [MIN_PAGE_SIZE, 20, 50]

function onPage(e: { page: number, rows: number }) {
  campaigns.setPage({ pageNumber: e.page + 1, pageSize: e.rows })
}

/**
 * FOUR COLUMNS AND A CHEVRON. Created left: the run says more about a campaign
 * than the day its record was typed in, and the record's date is one click
 * away on the campaign.
 */
const columns: AppDataTableColumn[] = [
  { key: 'campaign', header: 'Campaign' },
  { key: 'run', header: 'Run', style: 'width: 16rem' },
  { key: 'manager', header: 'Manager', style: 'width: 13rem' },
  { key: 'status', header: 'Status', class: 'whitespace-nowrap', style: 'width: 1%' },
  { key: 'open', header: '', class: 'w-10' },
]

/** The whole row opens the campaign, not only its name. */
function openCampaign(row: CampaignListItem) {
  return navigateTo(`/campaigns/${row.id}`)
}
</script>

<template>
  <section>
    <!-- A phone scrolls the figures sideways, one snap per tile, bleeding to
         the screen edge so the next tile peeks in and says there is more. -->
    <div
      data-testid="campaigns-stats"
      :data-layout="phone ? 'carousel' : 'grid'"
      :role="phone ? 'region' : undefined"
      :aria-label="phone ? 'Campaign figures' : undefined"
      class="mb-6"
      :class="phone
        ? '-mx-4 flex snap-x snap-mandatory gap-2 overflow-x-auto px-4 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden'
        : 'grid grid-cols-2 gap-4 md:grid-cols-3 xl:grid-cols-5'"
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
        :failed="!!campaigns.statisticsError"
        variant="vertical"
        :class="phone ? 'w-36 shrink-0 snap-start' : undefined"
      />
    </div>

    <!-- New campaign: a labelled button over the list, or on a phone the "+"
         in the green topbar. -->
    <AppActionBar v-if="hasPermission(srmPerm('campaigns', 'manage'))" v-slot="{ docked }" dock="app-topbar-actions">
      <UButton
        v-if="docked"
        icon="i-lucide-plus"
        aria-label="New campaign"
        size="lg"
        class="topbar-action"
        @click="navigateTo('/campaigns/new')"
      />
      <div v-else class="mb-6 flex justify-end">
        <UButton label="New Campaign" icon="i-lucide-plus" @click="navigateTo('/campaigns/new')" />
      </div>
    </AppActionBar>

    <AppCard flush>
      <!-- THE BAR HOLDS THE SEARCH AND STATUS. Type, the run window, tags and
           Include archived sit in the popover. -->
      <AppFilterBar
        data-testid="campaigns-filter-bar"
        :search="campaigns.search"
        search-placeholder="Search by name…"
        :has-active-filters="campaigns.hasActiveFilters"
        :search-size="phone ? 'xl' : 'sm'"
        @update:search="onSearch"
        @reset="campaigns.resetFilters()"
      >
        <CampaignFiltersSheet v-if="phone" />
        <template v-else>
          <AppSelectButton
            v-model="statusChoice"
            :options="STATUS_OPTIONS"
            option-label="label"
            option-value="value"
            :allow-empty="false"
            aria-label="Status"
          />
          <div class="ml-auto">
            <CampaignFilters />
          </div>
        </template>
      </AppFilterBar>

      <!-- PHONE: the whole row opens the campaign through its name, stretched
           over the row. Load more instead of pages. -->
      <template v-if="phone">
        <div v-if="!campaigns.items.length" class="py-2">
          <div v-if="campaigns.loading" class="flex flex-col" aria-busy="true">
            <USkeleton v-for="n in 6" :key="n" class="mx-4 my-3 h-14" />
          </div>
          <CampaignsListEmpty v-else />
        </div>
        <template v-else>
          <ul>
            <li
              v-for="c in campaigns.items"
              :key="c.id"
              data-testid="campaigns-phone-row"
              class="relative flex flex-col gap-2 border-b border-surface-100 px-4 py-3 has-[[data-test=campaign-open]:active]:bg-primary-50 has-[[data-test=campaign-open]:focus-visible]:outline-2 has-[[data-test=campaign-open]:focus-visible]:-outline-offset-2 has-[[data-test=campaign-open]:focus-visible]:outline-primary-600 dark:border-surface-800"
            >
              <div class="flex min-w-0 items-start gap-3">
                <span class="flex min-w-0 flex-1 flex-col gap-0.5">
                  <NuxtLink
                    :to="`/campaigns/${c.id}`"
                    data-test="campaign-open"
                    class="truncate text-[15px] font-semibold text-surface-900 outline-none after:absolute after:inset-0 dark:text-surface-50"
                  >{{ c.name }}</NuxtLink>
                  <span class="truncate text-[13px] text-surface-500 dark:text-surface-400">
                    {{ c.campaignType.name }} · <span :class="c.manager ? undefined : 'italic text-amber-700 dark:text-amber-400'">{{ c.manager?.name ?? 'No manager yet' }}</span>
                  </span>
                </span>
                <AppStatusChip :tone="statusTone[c.status.id] ?? 'neutral'" :label="c.status.name" class="shrink-0" />
              </div>
              <CampaignRun :campaign="c" inline />
            </li>
          </ul>
          <div class="flex flex-col items-center gap-2 px-4 py-4">
            <UButton
              v-if="campaigns.hasMore"
              data-testid="campaigns-load-more"
              color="neutral"
              variant="outline"
              size="lg"
              block
              label="Load more"
              :loading="campaigns.loadingMore"
              @click="campaigns.loadMore()"
            />
            <span data-testid="campaigns-phone-count" class="text-xs tabular-nums text-surface-500 dark:text-surface-400">
              Showing {{ campaigns.items.length }} of {{ campaigns.totalCount }} campaigns
            </span>
          </div>
        </template>
      </template>

      <AppDataTable
        v-else
        :value="campaigns.items"
        :loading="campaigns.loading"
        lazy
        :paginator="campaigns.totalCount > MIN_PAGE_SIZE"
        :total-records="campaigns.totalCount"
        :rows="campaigns.pageSize"
        :rows-per-page-options="rowsPerPageOptions"
        data-key="id"
        variant="flush"
        :columns="columns"
        row-hover
        @page="onPage"
        @row-click="openCampaign($event.data as CampaignListItem)"
      >
        <template #empty>
          <CampaignsListEmpty />
        </template>

        <!-- No width: it absorbs whatever the others leave. -->
        <template #campaign-cell="{ row: data }: { row: CampaignListItem }">
          <div class="min-w-0">
            <!-- Still a real link: keyboard focus, middle-click and copy-link
                 keep working. The row click is the pointer shortcut. -->
            <NuxtLink
              :to="`/campaigns/${data.id}`"
              class="block truncate text-sm font-semibold text-surface-900 hover:underline dark:text-surface-50"
              @click.stop
            >
              {{ data.name }}
            </NuxtLink>
            <p class="truncate text-xs text-surface-500 dark:text-surface-400">{{ data.campaignType.name }}</p>
          </div>
        </template>

        <template #run-cell="{ row: data }: { row: CampaignListItem }">
          <CampaignRun :campaign="data" />
        </template>

        <!-- Not a link: there is no user page to route to. An unassigned
             manager is said in words, in amber — it blocks the next edit. -->
        <template #manager-cell="{ row: data }: { row: CampaignListItem }">
          <div v-if="data.manager" class="flex min-w-0 items-center gap-2">
            <span
              aria-hidden="true"
              class="flex size-6 shrink-0 items-center justify-center bg-primary-500/10 text-2xs font-bold text-primary-600 dark:text-primary-400"
            >{{ initials(data.manager.name) }}</span>
            <span class="truncate text-[13px] text-surface-700 dark:text-surface-300">{{ data.manager.name }}</span>
          </div>
          <span v-else class="text-[13px] italic text-amber-700 dark:text-amber-400">No manager yet</span>
        </template>

        <template #status-cell="{ row: data }: { row: CampaignListItem }">
          <AppStatusChip :tone="statusTone[data.status.id] ?? 'neutral'" :label="data.status.name" />
        </template>

        <template #open-cell>
          <UIcon name="i-lucide-chevron-right" class="block text-base text-surface-400" />
        </template>
      </AppDataTable>
    </AppCard>
  </section>
</template>
