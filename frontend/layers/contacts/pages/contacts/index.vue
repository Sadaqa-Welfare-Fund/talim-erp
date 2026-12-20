<script setup lang="ts">
import { telHref } from '~~/layers/shared/utils/reach-links'
import { useContactsListStore } from '~~/layers/contacts/stores/useContactsListStore'
import type { Contact } from '~~/layers/contacts/types/contact'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { srmReadGuard } from '~~/layers/shared/composables/useSrmAccess'
import { entity } from '~~/layers/shared/theme/tokens'
import {
  STATUS_OPTIONS,
  fromStatusChoice,
  toStatusChoice,
  type StatusChoice,
} from '~~/layers/contacts/composables/useContactFilterDraft'
import type { AppDataTableColumn } from '~~/layers/shared/components/AppDataTable.vue'

definePageMeta({
  title: 'Contacts',
  subtitle: 'People across your partner network',
  layout: 'dashboard',
  middleware: srmReadGuard('contacts'),
})

const { initials } = useAppFormatters()
const { hasPermission } = useMyAccess()

// AppStatCard tones.
type Tone = 'primary' | 'success' | 'warn' | 'danger' | 'info' | 'neutral'

/**
 * The FIRST card is the module's own total, and its icon carries the MODULE's
 * colour (`accent`, from the `entity` palette) rather than a semantic tone —
 * every list page names its own total in the hue the chips and the detail
 * header already use for it. The rest of the strip stays semantic: `tone`
 * inks the figure only for act-on-me counts.
 *
 * "ALL Contacts", not "Total Contacts": the endpoint counts every contact,
 * INACTIVE ONES INCLUDED, and ignores every filter — so this figure and the
 * table's total answer different questions and will differ whenever a filter is
 * on. Active <= All is the same relationship, not a contradiction.
 *
 * FIVE OF THE ELEVEN PUBLISHED FIGURES. The endpoint also sends
 * `primaryForPartner` and four axes (`byContactType`, `byPreferredChannel`,
 * `byCountry`, `withLanguage`); none is rendered, and the word "Primary" is the
 * reason two of those omissions travel together.
 *
 * `byContactType[Primary]` is a CATEGORY several of a partner's contacts may
 * share; `primaryForPartner` is the partner's designation of ONE. The doc block
 * on `Contact` draws that line and the roster carries no type column to keep it
 * drawn — so this page shows NEITHER figure. The partner's designation is
 * answered where it belongs, on the partner's own primary-contact card.
 *
 * That the strip is short labels is what makes it readable, and short labels are
 * affordable only because nothing here competes with them: "WhatsApp" is
 * unambiguous while `byPreferredChannel[WhatsApp]` is off-screen, and it stops
 * being unambiguous the moment that bucket appears anywhere on this page.
 *
 * The mock this replaces is the evidence: its "WhatsApp: 96" matches neither
 * published figure, so no old label survives on the assumption it mapped to
 * something.
 */
/**
 * Explicitly annotated rather than `as const satisfies`. That idiom gives each
 * element its own literal type, so on a HETEROGENEOUS array — one card with
 * `accent`, four with `tone` — the union has neither property on every member
 * and `stat.tone` stops compiling. One shared type with both optional is what
 * the template actually needs.
 */
type StatCard = { label: string, value: number, icon: string, tone?: Tone, accent?: string }

const stats = computed<StatCard[]>(() => {
  const s = contacts.statistics
  return [
    { label: 'All Contacts', value: s?.total ?? 0, icon: 'i-lucide-id-card', accent: entity.contact },
    { label: 'Active', value: s?.active ?? 0, icon: 'i-lucide-circle-check', tone: 'success' },
    { label: 'Linked to Partner', value: s?.linkedToPartner ?? 0, icon: 'i-lucide-building-2', tone: 'info' },
    // "WhatsApp" reads unambiguously ONLY because this page shows no channel
    // breakdown: the tile counts contacts who HAVE a number, while
    // `byPreferredChannel[WhatsApp]` counts those who PREFER it. Render that
    // bucket anywhere on this page and both labels have to carry the difference.
    { label: 'WhatsApp', value: s?.whatsappReachable ?? 0, icon: 'i-tabler-brand-whatsapp', tone: 'success' },
    { label: 'Emergency', value: s?.emergencyContactOnFile ?? 0, icon: 'i-lucide-phone', tone: 'warn' },
  ]
})

/**
 * Skeletons cover the placeholder zeros, and KEEP covering them if the first
 * load failed — "0 contacts" is exactly the wrong thing to assert on the tile a
 * reader checks to ask whether the directory is empty. A LATER failure is
 * different: those counts are real, so they stay on screen.
 */
const statsPending = computed(() => contacts.statisticsLoading || contacts.statistics === null)

const contacts = useContactsListStore()

/**
 * BELOW `md` THE PAGE TAKES ITS PHONE SHAPE: the figures scroll sideways, the
 * bar keeps the search and one Filters button (`ContactFiltersSheet`, Status
 * included), and the table gives way to a list — name, role, partner, and the
 * email/call shortcuts — that grows with Load more instead of paging.
 */
const phone = useMediaQuery('(max-width: 767.98px)')
/**
 * Status as three segments in the bar: All, Active, Inactive. No `contactStatus`
 * catalogue exists — the endpoint filters on the `isActive` boolean, tri-state
 * in the store (undefined = All, param omitted).
 */
const statusChoice = computed<StatusChoice>({
  get: () => toStatusChoice(contacts.isActive),
  set: (choice) => {
    contacts.isActive = fromStatusChoice(choice)
    contacts.applyFilters()
  },
})

// Independent requests: the statistics endpoint takes no parameters, so it
// neither waits for the list nor is constrained by it.
onMounted(() => {
  // Load more grows from the top: a page number left by the desktop table
  // would start the phone list in the middle.
  if (phone.value) contacts.pageNumber = 1
  contacts.fetch()
  contacts.fetchStatistics()
})

// ── Search (debounced) ──────────────────────────────────────────────────────
// The store holds the term; typing shouldn't fire a request per keystroke.
let searchTimer: ReturnType<typeof setTimeout> | undefined
function onSearch(value: string) {
  contacts.search = value
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => contacts.applyFilters(), 300)
}
onBeforeUnmount(() => clearTimeout(searchTimer))

// ── Pagination — preserve filters, one-based store ↔ zero-based control. ─────
const MIN_PAGE_SIZE = 10
const rowsPerPageOptions = [MIN_PAGE_SIZE, 20, 50]

function onPage(e: { page: number, rows: number }) {
  contacts.setPage({ pageNumber: e.page + 1, pageSize: e.rows })
}

// ── Reach markers (copied from PartnerContactsPanel) ─────────────────────────
// The preferred channel marks the address it refers to. Only Email and Phone
// have an address on this row; any other preference marks nothing.
function prefers(data: Contact, channel: 'Email' | 'Phone'): boolean {
  return data.preferredChannel?.id === channel
}

// A star, not a "Preferred" chip: the marker only has to say WHICH address the
// contact prefers, and a chip per row costs real width in the Reach column. The
// tooltip + aria-label carry the meaning the words used to — an unlabelled icon
// would trade space for information.
const markerIcon = 'i-tabler-star-filled'
const markerClass = 'shrink-0 text-[10px] text-primary-500 dark:text-primary-400'

// Inactive rows are dimmed AND carry an Inactive chip — the chip carries the
// meaning; opacity alone fails anyone who cannot perceive the contrast.
function rowClass(data: Contact) {
  return data.isActive ? undefined : 'opacity-55'
}

/**
 * THREE COLUMNS AND A CHEVRON. The partner moved into the subtitle ("role at
 * partner") and the location left the list: the row says who someone is, where
 * they work and how to reach them; the rest is one click away on the contact.
 */
const columns: AppDataTableColumn[] = [
  { key: 'contact', header: 'Contact' },
  { key: 'reach', header: 'Reach', style: 'width: 18rem' },
  { key: 'status', header: 'Status', class: 'whitespace-nowrap', style: 'width: 1%' },
  { key: 'open', header: '', class: 'w-10' },
]

/** The whole row opens the contact, not only its name. */
function openContact(row: Contact) {
  return navigateTo(`/contacts/${row.id}`)
}
</script>

<template>
  <section>
    <!-- A phone scrolls the figures sideways, one snap per tile, bleeding to
         the screen edge so the next tile peeks in and says there is more. -->
    <div
      data-testid="contacts-stats"
      :data-layout="phone ? 'carousel' : 'grid'"
      :role="phone ? 'region' : undefined"
      :aria-label="phone ? 'Contact figures' : undefined"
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
        :failed="!!contacts.statisticsError"
        variant="vertical"
        :class="phone ? 'w-36 shrink-0 snap-start' : undefined"
      />
    </div>

    <!-- New contact: a labelled button over the list, or on a phone the "+"
         in the green topbar. -->
    <AppActionBar v-if="hasPermission(srmPerm('contacts', 'manage'))" v-slot="{ docked }" dock="app-topbar-actions">
      <UButton
        v-if="docked"
        icon="i-lucide-plus"
        aria-label="New contact"
        size="lg"
        class="topbar-action"
        @click="navigateTo('/contacts/new')"
      />
      <div v-else class="mb-6 flex justify-end">
        <UButton label="New Contact" icon="i-lucide-plus" @click="navigateTo('/contacts/new')" />
      </div>
    </AppActionBar>

    <AppCard flush>
      <!-- THE BAR HOLDS THE SEARCH AND ONE FILTER. Country, language and tags
           sit in the popover. -->
      <AppFilterBar
        data-testid="contacts-filter-bar"
        :search="contacts.search"
        search-placeholder="Search by name…"
        :has-active-filters="contacts.hasActiveFilters"
        :search-size="phone ? 'xl' : 'sm'"
        @update:search="onSearch"
        @reset="contacts.resetFilters()"
      >
        <ContactFiltersSheet v-if="phone" />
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
          <ContactFilters />
        </div>
        </template>
      </AppFilterBar>

      <!-- `flush`: AppCard is the single card, so the table drops its own
           border and radius. -->
      <!-- PHONE: the whole row opens the contact through its name, stretched
           over the row; the partner, email and call sit above it as links of
           their own. Load more instead of pages. -->
      <template v-if="phone">
        <div v-if="!contacts.items.length" class="py-2">
          <div v-if="contacts.loading" class="flex flex-col" aria-busy="true">
            <USkeleton v-for="n in 6" :key="n" class="mx-4 my-3 h-11" />
          </div>
          <ContactsListEmpty v-else />
        </div>
        <template v-else>
          <ul>
            <li
              v-for="c in contacts.items"
              :key="c.id"
              data-testid="contacts-phone-row"
              class="relative grid min-h-17 grid-cols-[2.5rem_minmax(0,1fr)_auto] items-center gap-x-3 border-b border-surface-100 px-4 py-2.5 has-[[data-test=contact-open]:active]:bg-primary-50 has-[[data-test=contact-open]:focus-visible]:outline-2 has-[[data-test=contact-open]:focus-visible]:-outline-offset-2 has-[[data-test=contact-open]:focus-visible]:outline-primary-600 dark:border-surface-800"
              :class="{ 'opacity-60': !c.isActive }"
            >
              <span
                aria-hidden="true"
                class="flex size-10 items-center justify-center bg-primary-500/10 text-sm font-bold text-primary-600 dark:text-primary-400"
              >{{ initials(c.name) }}</span>
              <span class="flex min-w-0 flex-col gap-0.5">
                <span class="flex min-w-0 items-center gap-1.5">
                  <NuxtLink
                    :to="`/contacts/${c.id}`"
                    data-test="contact-open"
                    class="truncate text-[15px] font-semibold text-surface-900 outline-none after:absolute after:inset-0 dark:text-surface-50"
                  >{{ c.name }}</NuxtLink>
                  <AppStatusChip v-if="!c.isActive" label="Inactive" class="shrink-0" />
                </span>
                <ContactRoleLine :contact="c" stacked />
              </span>
              <span class="relative z-10 flex">
                <UButton
                  v-if="c.email"
                  :to="`mailto:${c.email}`"
                  :aria-label="`Email ${c.name}`"
                  icon="i-lucide-mail"
                  color="neutral"
                  variant="ghost"
                  size="lg"
                />
                <UButton
                  v-if="c.phone"
                  :to="telHref(c.phone)"
                  :aria-label="`Call ${c.name}`"
                  icon="i-lucide-phone"
                  color="neutral"
                  variant="ghost"
                  size="lg"
                />
              </span>
            </li>
          </ul>
          <div class="flex flex-col items-center gap-2 px-4 py-4">
            <UButton
              v-if="contacts.hasMore"
              data-testid="contacts-load-more"
              color="neutral"
              variant="outline"
              size="lg"
              block
              label="Load more"
              :loading="contacts.loadingMore"
              @click="contacts.loadMore()"
            />
            <span data-testid="contacts-phone-count" class="text-xs tabular-nums text-surface-500 dark:text-surface-400">
              Showing {{ contacts.items.length }} of {{ contacts.totalCount }} contacts
            </span>
          </div>
        </template>
      </template>

      <AppDataTable
        v-else
        :value="contacts.items"
        :loading="contacts.loading"
        lazy
        :row-class="rowClass"
        :paginator="contacts.totalCount > MIN_PAGE_SIZE"
        :total-records="contacts.totalCount"
        :rows="contacts.pageSize"
        :rows-per-page-options="rowsPerPageOptions"
        data-key="id"
        variant="flush"
        :columns="columns"
        row-hover
        @page="onPage"
        @row-click="openContact($event.data as Contact)"
      >
        <template #empty>
          <ContactsListEmpty />
        </template>

        <!-- No width: it absorbs whatever the others leave. The name is what this
             table is scanned by. -->
        <template #contact-cell="{ row: data }: { row: Contact }">
          <div class="flex items-center gap-3">
            <div
              aria-hidden="true"
              class="flex size-8 shrink-0 items-center justify-center bg-primary-500/10 text-xs font-bold text-primary-600 dark:text-primary-400"
            >
              {{ initials(data.name) }}
            </div>
            <div class="min-w-0">
              <!-- Still a real link: keyboard focus, middle-click and copy-link
                   keep working. The row click is the pointer shortcut. -->
              <NuxtLink
                :to="`/contacts/${data.id}`"
                class="block truncate text-sm font-semibold text-surface-900 hover:underline dark:text-surface-50"
                @click.stop
              >
                {{ data.name }}
              </NuxtLink>
              <ContactRoleLine :contact="data" />
            </div>
          </div>
        </template>

        <!-- Capped, not shrunk. An email is real information and deserves room,
             but left unbounded it was the column competing with the name for
             the table's width — `truncate` inside needs a bound to act on. -->
        <template #reach-cell="{ row: data }: { row: Contact }">
            <div class="space-y-0.5">
              <div class="group flex items-center gap-1.5">
                <a
                  v-if="data.email"
                  :href="`mailto:${data.email}`"
                  class="flex min-w-0 items-center gap-1.5 text-[13px] text-primary-600 hover:underline dark:text-primary-400"
                  @click.stop
                >
                  <UIcon name="i-lucide-mail" class="text-2xs text-surface-400" />
                  <span class="truncate">{{ data.email }}</span>
                </a>
                <span v-else class="flex items-center gap-1.5 text-[13px] text-surface-400">
                  <UIcon name="i-lucide-mail" class="text-2xs" />—
                </span>
                <AppCopyButton v-if="data.email" :value="data.email" label="email" hover-reveal />
                <UTooltip v-if="data.email && prefers(data, 'Email')" text="Preferred channel" :content="{ side: 'top' }">
                  <UIcon :name="markerIcon" :class="markerClass" aria-label="Preferred channel" />
                </UTooltip>
              </div>

              <div class="group flex items-center gap-1.5">
                <a
                  v-if="data.phone"
                  :href="telHref(data.phone)"
                  class="flex min-w-0 items-center gap-1.5 text-[13px] text-primary-600 hover:underline dark:text-primary-400"
                  @click.stop
                >
                  <UIcon name="i-lucide-phone" class="text-2xs text-surface-400" />
                  <span class="tabular-nums">{{ data.phone }}</span>
                </a>
                <span v-else class="flex items-center gap-1.5 text-[13px] text-surface-400">
                  <UIcon name="i-lucide-phone" class="text-2xs" />—
                </span>
                <AppCopyButton v-if="data.phone" :value="data.phone" label="phone" hover-reveal />
                <UTooltip v-if="data.phone && prefers(data, 'Phone')" text="Preferred channel" :content="{ side: 'top' }">
                  <UIcon :name="markerIcon" :class="markerClass" aria-label="Preferred channel" />
                </UTooltip>
              </div>
            </div>
          </template>

        <template #status-cell="{ row: data }: { row: Contact }">
            <AppStatusChip
              :tone="data.isActive ? 'success' : 'neutral'"
              :label="data.isActive ? 'Active' : 'Inactive'"
            />
          </template>

        <template #open-cell>
          <UIcon name="i-lucide-chevron-right" class="block text-base text-surface-400" />
        </template>
      </AppDataTable>
    </AppCard>
  </section>
</template>
