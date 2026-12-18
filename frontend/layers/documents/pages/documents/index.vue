<script setup lang="ts">
/**
 * /documents — the workspace's documents.
 *
 * A `DataTable`, unlike `/notes`. That page is the app's only non-table list
 * because a note is two thousand characters of prose no cell holds, and there is
 * no note detail to open for the remainder. A document is the opposite — title,
 * type, owner, uploader, size, date, a row of fields — so this returns to the
 * house style and the notes exception stays an exception.
 *
 * ROW ACTIVATION OPENS THE DETAILS DIALOG, which stands in for the detail page
 * this resource cannot have: there is no `GET /api/documents/{id}` and no
 * `/documents/{id}` route, and none is needed, because the row already carries
 * the complete record.
 *
 * DOWNLOAD IS THE ONE ACTION ON THE ROW. Everything else — edit, delete — lives
 * in the dialog, following the app's rule that lists navigate and details act.
 * Download is excepted because it is where almost every visit ends, and the
 * dialog would make it two clicks. The reference implementation puts it on the
 * row for the same reason.
 *
 * UPLOAD is a dialog opened from a button above the table, the shape `/tasks`
 * uses for New Task. Gated on manage, and the owner is chosen inside — there is
 * no unowned document and no way to attach one later.
 */
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { useDocumentsListStore } from '~~/layers/documents/stores/useDocumentsListStore'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import type { Document, UpdateDocumentPayload } from '~~/layers/documents/types/document'
import { contentUrl } from '~~/layers/documents/constants/document-routes'
import { documentOwner, DOCUMENT_OWNER_KINDS } from '~~/layers/documents/constants/document-owner'
import { srmReadGuard } from '~~/layers/shared/composables/useSrmAccess'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { entity } from '~~/layers/shared/theme/tokens'
import type { AppDataTableColumn } from '~~/layers/shared/components/AppDataTable.vue'

definePageMeta({
  title: 'Documents',
  subtitle: 'Files attached to partners, campaigns, projects, contacts and tasks',
  layout: 'dashboard',
  middleware: srmReadGuard('documents'),
})

const docs = useDocumentsListStore()
const cat = useCataloguesStore()
const confirm = useAppConfirm()
const toast = useAppToast()
const { timeAgo, formatBytes } = useAppFormatters()
const { hasPermission } = useMyAccess()

const canManage = computed(() => hasPermission(srmPerm('documents', 'manage')))

/**
 * BELOW `md` THE PAGE TAKES ITS PHONE SHAPE, as the other lists do: the
 * figures scroll sideways, the bar keeps the search and one Filters button
 * (`DocumentFiltersSheet`), Upload is the "+" in the topbar, and the table
 * gives way to a list — title, type · record, uploader · when · size, and the
 * download — that grows with Load more.
 */
const phone = useMediaQuery('(max-width: 767.98px)')

// Independent requests: the statistics endpoint takes no parameters, so it
// neither waits for the list nor is constrained by it.
onMounted(() => {
  // Load more grows from the top: a page number left by the desktop table
  // would start the phone list in the middle.
  if (phone.value) docs.pageNumber = 1
  docs.fetch()
  docs.fetchStatistics()
  cat.ensureLoaded(['documentType', 'tag'])
})

/**
 * A CARD PER OWNER KIND, plus the library's total and its weight.
 *
 * A card per document TYPE would be more informative and is now buildable —
 * `byType` exists on the endpoint — but it is an OPEN axis: a dynamic catalogue
 * with GUID ids, so it needs a cap, a "+N more" disclosure and an empty state
 * rather than a fixed row of cards. Owner kind is closed and seeded, which is
 * why it is what the strip renders.
 *
 * TWO UNITS IN ONE ROW. Six tiles count DOCUMENTS; `Total Size` is a sum of
 * BYTES. The labels are what separate them, and nothing on this page may relate
 * the two — no share, no difference, no "average" beyond what a reader computes
 * themselves.
 *
 * THE SIZE IS NOT STORAGE USED. It sums the VISIBLE library only: deleted
 * documents still occupy blob storage and contribute nothing here, so labelling
 * this as consumed or billed would be wrong by exactly the deleted rows.
 *
 * NOT CLICKABLE. "Documents on any partner" is not expressible — the endpoint
 * offers five identifier arrays and no owner-KIND filter — so a card that looked
 * actionable would promise a query that cannot be made.
 */
/**
 * Bucket ids arrive CAPITALISED (`Partner`) while `DocumentOwnerKind` is
 * lower-case. The mapping is spelled out rather than assumed, and a kind this
 * client does not recognise still renders from the bucket's own `name` and
 * `count` — a missing tile would understate a total printed beside it.
 */
function kindMeta(bucketId: string) {
  return DOCUMENT_OWNER_KINDS.find((k) => k.kind === bucketId.toLowerCase())
}

const stats = computed(() => {
  const s = docs.statistics
  const buckets = s?.byOwnerKind
    // Before the first response there is nothing to map, so the strip renders
    // placeholders in the known order: labels and colours stay put and only the
    // numbers arrive, instead of the whole strip popping in.
    ?? DOCUMENT_OWNER_KINDS.map((k) => ({ id: k.kind, name: k.name, count: 0 }))

  return [
    { label: 'All Documents', value: s?.total ?? 0, icon: 'i-lucide-folder-open', accent: entity.documents },
    // Scaled with its unit, not grouped digits: `8,419,234,567` is legible and
    // still means nothing. `formatBytes` is the same helper the upload modal,
    // the panel and the details dialog already use.
    { label: 'Total Size', value: formatBytes(s?.totalSizeBytes ?? 0), icon: 'i-lucide-database', accent: entity.documents },
    ...buckets.map((bucket) => {
      const meta = kindMeta(bucket.id)
      return {
        label: `${meta?.name ?? bucket.name}s`,
        value: bucket.count,
        icon: meta?.icon ?? 'i-lucide-circle',
        accent: meta ? entity[meta.kind] : undefined,
      }
    }),
  ]
})

/**
 * Skeletons cover the placeholder zeros, and KEEP covering them if the first
 * load failed — "0 documents" is exactly the wrong thing to assert on the tile a
 * reader checks to ask whether anything has been uploaded. A LATER failure is
 * different: those counts are real, so they stay on screen.
 */
const statsPending = computed(() => docs.statisticsLoading || docs.statistics === null)

/**
 * DELETED IS NOT AN EIGHTH CARD. It counts documents OUTSIDE `total` — and
 * outside `totalSizeBytes` too — so in a row where the kind tiles sum to the
 * total, the only thing stopping a reader from computing 3120 + 84 would be a
 * label. A sentence beside the strip cannot be mistaken for a bucket.
 *
 * The verb is this module's: a document is DELETED where a note is RETRACTED.
 */
const deletedNote = computed(() => {
  const n = docs.statistics?.deleted ?? 0
  return n > 0
    ? `${n} deleted ${n === 1 ? 'document is' : 'documents are'} hidden from every view and not included above`
    : null
})

const MIN_PAGE_SIZE = 10
const rowsPerPageOptions = [MIN_PAGE_SIZE, 20, 50]

function onPage(e: { page: number, rows: number }) {
  // The paginator is zero-based; the API is one-based.
  docs.setPage({ pageNumber: e.page + 1, pageSize: e.rows })
}

// ── The details dialog ──────────────────────────────────────────────────────
const selected = ref<Document | null>(null)
const showDetails = ref(false)
const showEdit = ref(false)
const showUpload = ref(false)

/** Which note the dialog opens on — set when the reader tapped a note line on a phone card. */
const expandNoteId = ref<string | undefined>(undefined)

function openDetails(doc: Document, noteId?: string) {
  selected.value = doc
  expandNoteId.value = noteId
  showDetails.value = true
}

function openEdit() {
  showDetails.value = false
  showEdit.value = true
}

/**
 * THE PAGE WRITES, the modals only collect — see D14. Both forms emit a payload
 * and leave themselves open; closing on success and staying open on a refusal is
 * this page's decision, because it is the party that learns which happened.
 *
 * A panel does exactly the same against its own store, which is the point: the
 * forms never learn which surface mounted them.
 */
async function onUpload(payload: Parameters<typeof docs.create>[0]) {
  const res = await docs.create(payload)
  if (!res.isSuccess) return
  toast.success('Document uploaded')
  showUpload.value = false
}

async function onSaveEdit(payload: UpdateDocumentPayload) {
  const doc = selected.value
  if (!doc) return
  const res = await docs.update(doc.id, payload)
  if (!res.isSuccess) return
  toast.success('Document updated')
  showEdit.value = false
}

/**
 * NO AUTHOR RULE, and the divergence from notes is deliberate. `NotesPanel`
 * hides retract on another author's note because the server 403s; the documents
 * endpoint gates on `srm:documents.manage` alone and applies no author check.
 * Hiding this would withhold an action the server accepts, and the first person
 * with manage who cannot delete a colleague's file would be right to ask why.
 */
function askRemove() {
  const doc = selected.value
  if (!doc) return
  confirm.require({
    header: 'Delete document',
    message: `“${doc.title}” will be removed from every view and its file discarded. This cannot be undone.`,
    acceptLabel: 'Delete',
    rejectLabel: 'Cancel',
    acceptProps: { severity: 'danger', size: 'small' },
    rejectProps: { severity: 'secondary', text: true, size: 'small' },
    accept: async () => {
      const res = await docs.remove(doc.id)
      if (!res.isSuccess) return
      toast.success('Document deleted')
      showDetails.value = false
    },
  })
}

const columns: AppDataTableColumn[] = [
  // The type moved into the document cell (the type FILTER stays), making room for the notes.
  { key: 'document', header: 'Document' },
  { key: 'related-to', header: 'Related to' },
  { key: 'notes', header: 'Notes' },
  { key: 'uploaded-by', header: 'Uploaded by' },
  { key: 'size', header: 'Size' },
  { key: 'actions' },
]
</script>

<template>
  <section>
    <!-- Seven cards: four columns before seven, so no row is left with one.
         A phone scrolls them sideways, one snap per tile, bleeding to the
         screen edge so the next tile peeks in and says there is more. -->
    <div
      data-testid="documents-stats"
      :data-layout="phone ? 'carousel' : 'grid'"
      :role="phone ? 'region' : undefined"
      :aria-label="phone ? 'Document figures' : undefined"
      class="mb-6"
      :class="phone
        ? '-mx-4 flex snap-x snap-mandatory gap-2 overflow-x-auto px-4 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden'
        : 'grid grid-cols-2 gap-4 md:grid-cols-4 xl:grid-cols-7'"
    >
      <AppStatCard
        v-for="stat in stats"
        :key="stat.label"
        :label="stat.label"
        :value="stat.value"
        :icon="stat.icon"
        :accent="stat.accent"
        :loading="statsPending"
        :failed="!!docs.statisticsError"
        variant="vertical"
        :class="phone ? 'w-36 shrink-0 snap-start' : undefined"
      />
    </div>

    <!-- Outside the strip on purpose: these documents are in neither the total
         nor the size above, and an eighth card would sit in a row where the
         kind tiles do sum. -->
    <p v-if="deletedNote" class="-mt-4 mb-6 text-2xs text-surface-400">
      {{ deletedNote }}
    </p>

    <!-- Upload: a labelled button over the list, or on a phone the "+" in the
         green topbar. -->
    <AppActionBar v-if="canManage" v-slot="{ docked }" dock="app-topbar-actions">
      <UButton
        v-if="docked"
        icon="i-lucide-plus"
        aria-label="Upload document"
        size="lg"
        class="topbar-action"
        @click="showUpload = true"
      />
      <div v-else class="mb-6 flex justify-end">
        <UButton label="Upload Document" icon="i-lucide-upload" @click="showUpload = true" />
      </div>
    </AppActionBar>

    <AppCard flush>
      <AppFilterBar
        data-testid="documents-filter-bar"
        :search="docs.search"
        search-placeholder="Search title and description…"
        :has-active-filters="docs.hasActiveFilters"
        :search-size="phone ? 'xl' : 'sm'"
        @update:search="docs.search = $event; docs.applyFilters()"
        @reset="docs.resetFilters()"
      >
        <DocumentFiltersSheet v-if="phone" />
        <template v-else>
          <!-- Search and TYPE in the bar: "where is the MoU" is the question this
               page exists to answer. The record, tags, uploader and window sit
               in the Filters popover. -->
          <USelectMenu
            v-model="docs.documentTypeIds"
            :items="cat.options('documentType')"
            label-key="name"
            value-key="id"
            multiple
            placeholder="Any type"
            size="sm"
            class="w-52"
            @update:model-value="docs.applyFilters()"
          >
            <template #default="{ modelValue, ui }">
              <AppMultiSelectValue :model-value="modelValue" :items="cat.options('documentType')" :max-labels="2" placeholder="Any type" :ui="ui" />
            </template>
          </USelectMenu>

          <div class="ml-auto">
            <DocumentFilters />
          </div>
        </template>
      </AppFilterBar>

      <!-- PHONE: the row opens the details through its title, stretched over the
           row; the download sits above that layer. Load more instead of pages. -->
      <template v-if="phone">
        <div v-if="!docs.items.length" class="py-2">
          <div v-if="docs.loading" class="flex flex-col" aria-busy="true">
            <USkeleton v-for="n in 6" :key="n" class="mx-4 my-3 h-14" />
          </div>
          <AppFailedState
            v-else-if="docs.error"
            compact
            title="Documents could not be loaded"
            :retrying="docs.loading"
            @retry="docs.fetch()"
          />
          <AppEmptyState
            v-else-if="docs.hasActiveFilters"
            compact
            icon="i-lucide-funnel-x"
            title="No documents match these filters"
            subtitle="Try a wider date range, another record, or clear the filters."
          />
          <AppEmptyState
            v-else
            compact
            icon="i-lucide-folder-open"
            title="No documents yet"
            subtitle="Documents are uploaded from a partner, campaign, project, contact or task."
          />
        </div>
        <template v-else>
          <ul>
            <li
              v-for="d in docs.items"
              :key="d.id"
              data-testid="documents-phone-row"
              class="border-b border-surface-100 dark:border-surface-800"
            >
              <DocumentCard :document="d" show-owner @open="openDetails(d, $event)" />
            </li>
          </ul>
          <div class="flex flex-col items-center gap-2 px-4 py-4">
            <UButton
              v-if="docs.hasMore"
              data-testid="documents-load-more"
              color="neutral"
              variant="outline"
              size="lg"
              block
              label="Load more"
              :loading="docs.loadingMore"
              @click="docs.loadMore()"
            />
            <span data-testid="documents-phone-count" class="text-xs tabular-nums text-surface-500 dark:text-surface-400">
              Showing {{ docs.items.length }} of {{ docs.totalCount }} documents
            </span>
          </div>
        </template>
      </template>

      <AppDataTable
        v-else
        :value="docs.items"
        :loading="docs.loading"
        lazy
        :paginator="docs.totalCount > MIN_PAGE_SIZE"
        :total-records="docs.totalCount"
        :rows="docs.pageSize"
        :rows-per-page-options="rowsPerPageOptions"
        data-key="id"
        row-hover
        variant="flush" :columns="columns"
        @page="onPage"
        @row-click="openDetails($event.data as Document)"
      >
        <template #empty>
          <!-- An over-narrow filter and an empty workspace are different
               problems. Offering "clear filters" on a genuinely empty workspace
               sends someone hunting for a filter that is not set. -->
          <!-- Checked first: a failed read leaves no rows, and without this the
               empty statement below would claim there are none. -->
          <AppFailedState
            v-if="docs.error"
            compact
            title="Documents could not be loaded"
            :retrying="docs.loading"
            @retry="docs.fetch()"
          />
          <AppEmptyState
            v-else-if="docs.hasActiveFilters"
            compact
            icon="i-lucide-funnel-x"
            title="No documents match these filters"
            subtitle="Try a wider date range, another record, or clear the filters."
          />
          <AppEmptyState
            v-else
            compact
            icon="i-lucide-folder-open"
            title="No documents yet"
            subtitle="Documents are uploaded from a partner, campaign, project, contact or task."
          />
        </template>

        <template #document-cell="{ row: data }: { row: Document }">
            <div class="flex items-start gap-3">
              <!-- The image itself, or the format's file icon, from the SNIFFED
                   content type, so it describes the file even when the upload
                   declared something else. -->
              <DocumentThumb :document="data" />
              <div class="min-w-0">
                <p class="truncate text-[13px] font-semibold text-surface-800 dark:text-surface-200">
                  {{ data.title }}
                </p>
                <!-- The DOCUMENTS module colour: a type judges nothing, so it takes a categorical hue. -->
                <span
                  class="mt-0.5 inline-flex items-center px-1.5 py-0.5 text-[10px] font-medium"
                  :class="entity.documents"
                >
                  {{ data.documentType.name }}
                </span>
                <p v-if="data.description" class="truncate text-2xs text-surface-400">
                  {{ data.description }}
                </p>
                <TagChips :tags="data.tags" :max="3" class="mt-1" />
              </div>
            </div>
          </template>

        <template #notes-cell="{ row: data }: { row: Document }">
            <DocumentNotesCell :notes="data.notes ?? []" />
          </template>

        <template #related-to-cell="{ row: data }: { row: Document }">
            <!-- The OWNER's module colour, not the documents one — the two chips
                 in a row say different things and must not look alike. -->
            <NuxtLink
              v-if="documentOwner(data)"
              :to="documentOwner(data)!.to"
              class="inline-flex max-w-[14rem] items-center gap-1.5 px-2 py-0.5 text-2xs font-medium transition hover:brightness-95 dark:hover:brightness-110"
              :class="documentOwner(data)!.classes"
              @click.stop
            >
              <UIcon :name="documentOwner(data)!.icon" class="text-[10px]" />
              <span class="truncate">{{ documentOwner(data)!.name }}</span>
            </NuxtLink>
            <span v-else class="text-surface-400">—</span>
          </template>

        <template #uploaded-by-cell="{ row: data }: { row: Document }">
            <p class="text-[13px] text-surface-700 dark:text-surface-300">{{ data.uploadedBy.name }}</p>
            <p class="text-2xs text-surface-400">{{ timeAgo(data.createdOnUtc) }}</p>
          </template>

        <template #size-cell="{ row: data }: { row: Document }">
            <span class="text-[13px] tabular-nums text-surface-500 dark:text-surface-400">
              {{ formatBytes(data.sizeBytes) }}
            </span>
          </template>

        <!-- READ, not manage, and ungated for that reason. The API gates the
             content on `documents.read` deliberately — "a document's bytes are
             the document" (`SrmPermissions.Documents`) — so hiding the control
             from a reader would withhold nothing, only imply a boundary the
             server does not draw. A reader can already reach the route; the
             column is what makes that reachable without knowing the URL. -->
        <template #actions-cell="{ row: data }: { row: Document }">
            <!-- The only action on a row, and the exception to actions living in
                 the detail. `title` carries the REAL file name, which the
                 document's title does not show.
                 `@click.stop` so downloading does not also open the dialog. -->
            <a
              :href="contentUrl(data.id)"
              :download="data.originalFileName"
              :title="data.originalFileName"
              :aria-label="`Download ${data.originalFileName}`"
              class="inline-flex h-8 w-8 items-center justify-center text-surface-500 transition hover:bg-surface-100 hover:text-surface-800 dark:text-surface-400 dark:hover:bg-surface-700 dark:hover:text-surface-100"
              @click.stop
            >
              <UIcon name="i-lucide-download" class="text-[13px]" />
            </a>
          </template>
      </AppDataTable>
    </AppCard>

    <DocumentDetailsDialog
      v-if="selected"
      v-model:visible="showDetails"
      :document="selected"
      :can-manage="canManage"
      :expand-note-id="expandNoteId"
      @edit="openEdit"
      @remove="askRemove"
    />

    <DocumentEditModal
      v-if="selected && canManage"
      v-model:visible="showEdit"
      :document="selected"
      :saving="docs.saving"
      @submit="onSaveEdit"
    />

    <!-- No owner props: OPEN mode, so the modal asks what to attach to. A record's
         panel passes an owner and gets the locked banner instead.
         The store reloads the list with the caller's filters intact — the new
         document may fall outside them and not appear, and the toast is what
         confirms the write. -->
    <DocumentUploadModal
      v-if="canManage"
      v-model:visible="showUpload"
      :saving="docs.saving"
      @submit="onUpload"
    />
  </section>
</template>
