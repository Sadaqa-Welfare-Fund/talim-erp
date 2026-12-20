<script setup lang="ts">
/**
 * DocumentsPanel — a record's documents, embedded in its detail page.
 *
 * ONE PARAMETERISED COMPONENT for all five owner kinds, from its first use. Only
 * the task strip mounts it today; partner, campaign, project and contact want
 * the same panel, the store is already owner-parameterised because the
 * endpoint's filters are, and a `TaskDocumentsPanel` hard-coding `taskIds` would
 * be copied four times before anyone noticed. The tasks module has four sibling
 * panels and earned them by differing in their create-blocked wording; these
 * would differ in one loader argument.
 *
 * A `DataTable`, matching every other panel in the app — and WITHOUT AN OWNER
 * COLUMN, because the owner is the page it sits on. That column is the only
 * structural difference from `/documents`.
 *
 * ITS OWN STORE. `useDocumentsPanelStore` exists so a panel cannot clobber the
 * filters someone left on `/documents`, and a page reload cannot clobber a
 * panel. Two surfaces, two queries.
 *
 * NO OWNER-STATE GATE. A document is a record of fact and is often most valuable
 * on a closed record — the signed agreement of a partner since archived is
 * exactly the one worth keeping. The tasks panels refuse new work on a closed
 * record; this one does not, for the same reason the notes panel does not.
 *
 * THE WRITES LIVE HERE, not in the modals. Both forms emit a payload and leave
 * themselves open; this panel calls its store and decides whether to close. See
 * design D14 — the same forms serve `/documents`, which writes through a
 * different store.
 */
import { useDocumentsPanelStore } from '~~/layers/documents/stores/useDocumentsPanelStore'
import type { Document, DocumentOwnerKind, UpdateDocumentPayload } from '~~/layers/documents/types/document'
import { contentUrl } from '~~/layers/documents/constants/document-routes'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { entity } from '~~/layers/shared/theme/tokens'
import type { AppDataTableColumn } from '~~/layers/shared/components/AppDataTable.vue'

const props = defineProps<{
  ownerKind: DocumentOwnerKind
  ownerId: string
  /** Named in the upload modal's locked banner. */
  ownerName?: string
}>()

const docs = useDocumentsPanelStore()
const confirm = useAppConfirm()
const toast = useAppToast()
const { timeAgo, formatBytes } = useAppFormatters()
const { hasPermission } = useMyAccess()

const canManage = computed(() => hasPermission(srmPerm('documents', 'manage')))

onMounted(() => docs.loadForOwner(props.ownerKind, props.ownerId))

const selected = ref<Document | null>(null)
const showDetails = ref(false)
const showEdit = ref(false)
const showUpload = ref(false)

const phone = useMediaQuery('(max-width: 767.98px)')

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

async function onUpload(payload: Parameters<typeof docs.create>[0]) {
  // The store forces the owner from the record this panel is showing, so the
  // payload's own owner is ignored here — the modal's locked banner and the
  // store's target cannot disagree.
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
 * NO AUTHOR RULE. The endpoint gates on `srm:documents.manage` alone — unlike a
 * note's retract, which the server refuses for anyone but the author. Hiding
 * this would withhold an action the server accepts.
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
  // The type moved into the document cell, making room for what was said about the file.
  { key: 'document', header: 'Document' },
  { key: 'notes', header: 'Notes' },
  // No owner column: the owner is the page this panel sits on.
  { key: 'uploaded-by', header: 'Uploaded by' },
  { key: 'size', header: 'Size' },
  // READ, not manage, and ungated for that reason — see the download link below.
  { key: 'download' },
]
</script>

<template>
  <div>
    <div class="mb-4 flex flex-wrap items-center justify-between gap-3">
      <p class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">
        {{ docs.totalCount }} {{ docs.totalCount === 1 ? 'document' : 'documents' }}
      </p>
      <UButton
        v-if="canManage"
        label="New Document"
        icon="i-lucide-plus"
        @click="showUpload = true"
      />
    </div>

    <div v-if="docs.loading && !docs.items.length" class="flex justify-center py-12">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <AppEmptyState
      v-else-if="!docs.items.length"
      compact
      icon="i-lucide-folder-open"
      title="No documents yet"
      subtitle="Attach an agreement, a report, or a signed copy."
    />

    <div v-else>
      <!-- PHONE: a card per document — the columns would not fit. Same paging as the table. -->
      <ul v-if="phone" class="divide-y divide-surface-100 dark:divide-surface-800">
        <li v-for="d in docs.items" :key="d.id">
          <DocumentCard :document="d" @open="openDetails(d, $event)" />
        </li>
      </ul>

      <AppDataTable
        v-else
        :value="docs.items"
        data-key="id"
        row-hover
        variant="flush"
        :columns="columns"
        @row-click="openDetails($event.data)"
      >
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

        <!-- No owner column: the owner is the page this panel sits on. -->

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
        <template #download-cell="{ row: data }: { row: Document }">
          <!-- The one action on a row, as on the list page. `title` carries the
               REAL file name, which the document's title does not show.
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

      <AppPaginator
        :rows="docs.pageSize"
        :total-records="docs.totalCount"
        :page-number="docs.query.pageNumber"
        @page="docs.setPage($event)"
      />
    </div>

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

    <!-- LOCKED mode: the owner comes from the panel, so the modal shows a banner
         instead of the picker. Born linked, the app's pattern for a record's
         children. -->
    <DocumentUploadModal
      v-if="canManage"
      v-model:visible="showUpload"
      :owner-kind="ownerKind"
      :owner-id="ownerId"
      :owner-name="ownerName"
      :saving="docs.saving"
      @submit="onUpload"
    />
  </div>
</template>
