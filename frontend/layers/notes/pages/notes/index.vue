<script setup lang="ts">
/**
 * /notes — the workspace's notes, newest first.
 *
 * A FEED, NOT A `DataTable`, and it is the only list page in this app that is
 * not one. `/tasks`, `/projects`, `/campaigns` and `/contacts` are all tables;
 * this one deliberately breaks with them, because the `notes` capability
 * requires it:
 *
 *   "Notes SHALL render as a chronological record, newest first […] They SHALL
 *    NOT render as a table: a note is prose up to two thousand characters, not a
 *    row of fields."
 *
 * The rule holds harder here than in a panel. A table cell shows roughly sixty of
 * those two thousand characters, and a truncated row is a PROMISE OF A DETAIL
 * PAGE — which notes do not have and cannot justify: the list already returns the
 * whole record, and notes cannot be edited. The reader would be shown a fragment
 * with no way to finish it, on the page whose only job is reading notes.
 *
 * If you are here to make this consistent with the other four: that is the
 * argument you have to beat, and the requirement lives in the capability rather
 * than in this file.
 *
 * A CREATE TRIGGER, in the shape `/tasks` uses. `NoteCreateModal` has two modes:
 * the panels give it an owner and get a locked banner, this page gives it none
 * and gets `NoteOwnerPicker` — kind, then record. It opened without one, on the
 * reasoning that a note is written about a record you are looking at; the picker
 * is what makes choosing blind unnecessary.
 */
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { useNotesListStore } from '~~/layers/notes/stores/useNotesListStore'
import type { Note } from '~~/layers/notes/types/note'
import { NOTE_OWNER_KINDS } from '~~/layers/notes/constants/note-owner'
import { srmReadGuard } from '~~/layers/shared/composables/useSrmAccess'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { entity } from '~~/layers/shared/theme/tokens'

definePageMeta({
  title: 'Notes',
  subtitle: 'What has been written across partners, campaigns, projects, contacts and tasks',
  layout: 'dashboard',
  middleware: srmReadGuard('notes'),
})

const notes = useNotesListStore()
const cat = useCataloguesStore()
// The directory offers active tags only; a selected tag retired since keeps its name from the rows on screen.
const tagFilterItems = computed(() =>
  cat.optionsForFilter('tag', notes.tagIds, notes.items.flatMap((row) => row.tags)),
)
const confirm = useAppConfirm()
const toast = useAppToast()
const { hasPermission } = useMyAccess()
const { id: myUserId } = useMyAccess()

const canManage = computed(() => hasPermission(srmPerm('notes', 'manage')))

const showCreate = ref(false)

/**
 * Why a note cannot be written right now, or null when it can. The one case is
 * an account not mirrored locally.
 *
 * NOT because the payload cannot be built — the author left the write and comes
 * from the token now. Because the server resolves that token to a local user and
 * refuses when it cannot. Same outcome, different reason; `NotesPanel` carries
 * the long version, including the deactivated-mirror case this does not catch.
 *
 * Disabled-with-a-tooltip rather than hidden — the same shape `NotesPanel` uses,
 * because the reason is worth saying.
 */
const createBlockedReason = computed<string | null>(() =>
  myUserId.value == null
    ? 'Your account is not yet linked to a directory user, so notes cannot be written from it'
    : null,
)

function onCreated() {
  // Nothing to do: `useNotesListStore.create` already reloaded the page with the
  // caller's filters intact. The toast is what confirms the write — the new note
  // may fall outside those filters and not appear, and widening them silently
  // would be the larger surprise.
}

/**
 * A CARD PER OWNER KIND, task included. Four kinds beside a total would not sum
 * — which was invisible while the numbers were invented and would be an
 * arithmetic error now that they are real: the server derives `total` FROM this
 * partition, so the five counts sum to it by construction.
 *
 * EACH CARD TAKES ITS KIND'S COLOUR, and the feed's owner chips take the same
 * one. That pairing is the point — the hue alone says which kind a note belongs
 * to, with no label to read. The colours come from `NOTE_OWNER_KINDS`, the same
 * table the chips and the filter read, so the two can never disagree.
 *
 * Total carries the MODULE's own colour, the rule every list page follows: the
 * first card reads "Total <module>" in that module's hue. The five beside it
 * carry their OWNER's colours instead.
 *
 * NOT CLICKABLE, and not by omission. "Notes on any partner" is not a query the
 * endpoint can express — it offers five identifier arrays and no owner-KIND
 * filter — so a card that looked actionable would promise something unbuildable.
 */
/**
 * Bucket ids arrive CAPITALISED (`Partner`) while `NoteOwnerKind` is lower-case.
 * The mapping is spelled out rather than assumed, and a kind this client does
 * not recognise still renders from the bucket's own `name` and `count` — a
 * missing tile would understate a total printed beside it.
 */
function kindMeta(bucketId: string) {
  return NOTE_OWNER_KINDS.find((k) => k.kind === bucketId.toLowerCase())
}

const stats = computed(() => {
  const s = notes.statistics
  const buckets = s?.byOwnerKind
    // Before the first response there is nothing to map, so the strip renders
    // placeholders in the known order: labels and colours stay put and only the
    // numbers arrive, instead of the whole strip popping in.
    ?? NOTE_OWNER_KINDS.map((k) => ({ id: k.kind, name: k.name, count: 0 }))

  return [
    { label: 'All Notes', value: s?.total ?? 0, icon: 'i-lucide-messages-square', accent: entity.notes },
    ...buckets.map((bucket) => {
      const meta = kindMeta(bucket.id)
      return {
        // Plural: a card counts many, while the picker labels one.
        label: `${meta?.name ?? bucket.name}s`,
        value: bucket.count,
        icon: meta?.icon ?? 'i-lucide-circle',
        accent: meta?.classes,
      }
    }),
  ]
})

/**
 * Skeletons cover the placeholder zeros, and KEEP covering them if the first
 * load failed — "0 notes" is exactly the wrong thing to assert on the tile a
 * reader checks to ask whether anything has been recorded. A LATER failure is
 * different: those counts are real, so they stay on screen.
 */
const statsPending = computed(() => notes.statisticsLoading || notes.statistics === null)

/**
 * RETRACTED IS NOT A SEVENTH CARD, and that is structural rather than cosmetic.
 * It counts notes OUTSIDE `total` — soft-deleted rows no read reaches — so in a
 * row where six figures sum, the only thing stopping a reader from computing
 * 1240 + 37 would be a label. A sentence beside the strip cannot be mistaken for
 * a bucket. `total + retracted` is not a quantity this page may display.
 */
const retractedNote = computed(() => {
  const n = notes.statistics?.retracted ?? 0
  return n > 0
    ? `${n} retracted ${n === 1 ? 'note is' : 'notes are'} hidden from every view and not included above`
    : null
})

/**
 * BELOW `md` THE PAGE TAKES ITS PHONE SHAPE, as the other lists do: the figures
 * scroll sideways, the bar keeps the search and one Filters button
 * (`NoteFiltersSheet`, the record and tags included), New note is the "+" in
 * the topbar, and the feed grows with Load more instead of pages.
 */
const phone = useMediaQuery('(max-width: 767.98px)')

// Paginate from FIVE. Notes are prose — five entries already fill the viewport,
// where five table rows would look empty. The panels settled on five for the
// same reason.
const MIN_PAGE_SIZE = 5
const rowsPerPageOptions = [MIN_PAGE_SIZE, 10, 20, 50]

// Independent requests: the statistics endpoint takes no parameters, so it
// neither waits for the feed nor is constrained by it.
onMounted(() => {
  // Load more grows from the top: a page number left by the desktop pager
  // would start the phone feed in the middle.
  if (phone.value) notes.pageNumber = 1
  notes.fetch()
  notes.fetchStatistics()
  // The toolbar's tag filter reads this.
  cat.ensureLoaded(['tag'])
})

function onPage(e: { page: number, rows: number }) {
  // The paginator is zero-based; the API is one-based.
  notes.setPage({ pageNumber: e.page + 1, pageSize: e.rows })
}

/**
 * Only your own notes. The server answers 403 for anyone else's, so offering the
 * control would produce a refusal the caller could have been spared. Hiding it
 * hides nothing readable: the body stays, exactly as the server intends.
 */
function isMine(note: Note): boolean {
  return !!myUserId.value && note.author.id === myUserId.value
}

function askRetract(note: Note) {
  confirm.require({
    header: 'Retract note',
    message: 'This note will be removed from every view. Notes cannot be edited, so this cannot be undone.',
    acceptLabel: 'Retract',
    rejectLabel: 'Cancel',
    acceptProps: { severity: 'danger', size: 'small' },
    rejectProps: { severity: 'secondary', text: true, size: 'small' },
    accept: async () => {
      const res = await notes.retract(note.id)
      if (res.isSuccess) toast.success('Note retracted')
    },
  })
}
</script>

<template>
  <section>
    <!-- Six cards need three columns before they need six; the five-card strips
         elsewhere go straight to `md:grid-cols-5`. A phone scrolls them
         sideways, one snap per tile, bleeding to the screen edge so the next
         tile peeks in and says there is more. -->
    <div
      data-testid="notes-stats"
      :data-layout="phone ? 'carousel' : 'grid'"
      :role="phone ? 'region' : undefined"
      :aria-label="phone ? 'Note figures' : undefined"
      class="mb-6"
      :class="phone
        ? '-mx-4 flex snap-x snap-mandatory gap-2 overflow-x-auto px-4 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden'
        : 'grid grid-cols-2 gap-4 md:grid-cols-3 lg:grid-cols-6'"
    >
      <AppStatCard
        v-for="stat in stats"
        :key="stat.label"
        :label="stat.label"
        :value="stat.value"
        :icon="stat.icon"
        :accent="stat.accent"
        :loading="statsPending"
        :failed="!!notes.statisticsError"
        variant="vertical"
        :class="phone ? 'w-36 shrink-0 snap-start' : undefined"
      />
    </div>

    <!-- Outside the strip on purpose: these notes are not in the total above,
         and a seventh card would sit in a row where every other figure sums. -->
    <p v-if="retractedNote" class="-mt-4 mb-6 text-2xs text-surface-400">
      {{ retractedNote }}
    </p>

    <!-- New note: a labelled button over the feed, or on a phone the "+" in
         the green topbar. -->
    <AppActionBar v-if="canManage" v-slot="{ docked }" dock="app-topbar-actions">
      <UButton
        v-if="docked"
        icon="i-lucide-plus"
        aria-label="New note"
        size="lg"
        class="topbar-action"
        :disabled="!!createBlockedReason"
        @click="showCreate = true"
      />
      <div v-else class="mb-6 flex justify-end">
        <UTooltip :text="createBlockedReason ?? undefined" :content="{ side: 'top' }">
          <UButton
            label="New Note"
            icon="i-lucide-plus"
            :disabled="!!createBlockedReason"
            @click="showCreate = true"
          />
        </UTooltip>
      </div>
    </AppActionBar>

    <!-- No owner props — the modal opens UNLOCKED and asks what the note
         attaches to. The panels pass an owner and get the locked banner. -->
    <NoteCreateModal
      v-if="canManage && myUserId"
      v-model:visible="showCreate"
      @created="onCreated"
    />

    <div
      class="border border-surface-200 bg-surface-0 dark:border-surface-700 dark:bg-surface-800"
    >
      <AppFilterBar
        data-testid="notes-filter-bar"
        :search="notes.search"
        search-placeholder="Search notes…"
        :has-active-filters="notes.hasActiveFilters"
        :search-size="phone ? 'xl' : 'sm'"
        @update:search="notes.search = $event; notes.applyFilters()"
        @reset="notes.resetFilters()"
      >
        <NoteFiltersSheet v-if="phone" />
        <template v-else>
          <!-- Owner in the ALWAYS-VISIBLE row: "what do we have on Acme" is one of
               the two questions this page exists to answer. Author and date refine
               a set you already have, so they sit in the popover. -->
          <NoteOwnerFilter v-model="notes.owner" @change="notes.applyFilters()" />
          <!-- Tags beside the owner: filing is the other way into "what do we have on X". AND, like every list. -->
          <USelectMenu
            v-model="notes.tagIds"
            :items="tagFilterItems"
            label-key="name"
            value-key="id"
            multiple
            placeholder="Tags"
            size="sm"
            class="w-44"
            @update:model-value="notes.applyFilters()"
          >
            <template #default="{ modelValue, ui }">
              <AppMultiSelectValue :model-value="modelValue" :items="tagFilterItems" :max-labels="2" placeholder="Tags" :ui="ui" />
            </template>
          </USelectMenu>

          <div class="ml-auto">
            <NoteFilters />
          </div>
        </template>
      </AppFilterBar>

      <div v-if="notes.loading && !notes.items.length" class="flex justify-center py-16">
        <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
      </div>

      <!-- A failed read leaves no entries; checked before the empty statements
           so it is never printed as "no notes". -->
      <AppFailedState
        class="mx-4 my-3"
        v-else-if="notes.error && !notes.items.length"
        title="Notes could not be loaded"
        :retrying="notes.loading"
        @retry="notes.fetch()"
      />

      <!-- An over-narrow filter and an empty workspace are different problems and
           get different words. Offering "clear filters" on a genuinely empty
           workspace would send someone looking for a filter that is not set. -->
      <AppEmptyState
        class="mx-4 my-3"
        v-else-if="!notes.items.length && notes.hasActiveFilters"
        icon="i-lucide-funnel-x"
        title="No notes match these filters"
        subtitle="Try a wider date range, another record, or clear the filters."
      />
      <AppEmptyState
        class="mx-4 my-3"
        v-else-if="!notes.items.length"
        icon="i-lucide-messages-square"
        title="No notes yet"
        subtitle="Notes are written from a partner, campaign, project, contact or task."
      />

      <div v-else class="px-4 pb-2">
        <ol>
          <li v-for="(note, i) in notes.items" :key="note.id">
            <USeparator v-if="i > 0" class="!my-0" />

            <!-- `show-owner`, unlike the panels: this feed mixes records, so which
                 one a note is about is the field every entry needs. -->
            <NoteEntry
              :note="note"
              show-owner
              :can-retract="canManage && isMine(note)"
              @retract="askRetract"
            />
          </li>
        </ol>

        <!-- `AppPager` rather than `AppPaginator`, which deliberately offers no
             page-size selector: it exists for embedded panels, whose size is
             fixed. A full list page offers 5/10/20/50 through the same pager the
             table pages get from `AppDataTable`. -->
        <!-- PHONE: Load more, appending under the notes already read. -->
        <div v-if="phone" class="flex flex-col items-center gap-2 py-4">
          <UButton
            v-if="notes.hasMore"
            data-testid="notes-load-more"
            color="neutral"
            variant="outline"
            size="lg"
            block
            label="Load more"
            :loading="notes.loadingMore"
            @click="notes.loadMore()"
          />
          <span data-testid="notes-phone-count" class="text-xs tabular-nums text-surface-500 dark:text-surface-400">
            Showing {{ notes.items.length }} of {{ notes.totalCount }} notes
          </span>
        </div>
        <AppPager
          v-else-if="notes.totalCount > MIN_PAGE_SIZE"
          :page="notes.pageNumber"
          :rows="notes.pageSize"
          :total-records="notes.totalCount"
          :rows-per-page-options="rowsPerPageOptions"
          @page="onPage"
        />
      </div>
    </div>
  </section>
</template>
