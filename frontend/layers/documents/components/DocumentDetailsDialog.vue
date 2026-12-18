<script setup lang="ts">
/**
 * DocumentDetailsDialog — everything known about one document, plus its actions.
 *
 * THIS IS THE DETAIL PAGE. There is no `GET /api/documents/{id}` and no
 * `/documents/{id}` route, and neither is missing: the list row is the COMPLETE
 * record, so a detail page would re-render what the caller is already looking at
 * one navigation away. The dialog opens having issued NO REQUEST.
 *
 * It is also where the actions live. This app's rule is that lists navigate and
 * details act — not one of the five list pages carries an actions column, and
 * `Menu` appears only in `*StatusActions` on detail pages. That rule holds here
 * with the dialog standing in for the page. The single exception is download,
 * which also sits on the row: it is the action most visits end in, and two
 * clicks for it would be a tax on the common case.
 *
 * PREVIEW IS IMAGES AND NOTHING ELSE, and the dialog is named for details rather
 * than preview precisely so that is not a failure. A PDF showing its file card
 * under "Details" is complete; the same card under "Preview" reads as broken.
 */
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import type { Document } from '~~/layers/documents/types/document'
import { contentUrl } from '~~/layers/documents/constants/document-routes'
import { documentOwner } from '~~/layers/documents/constants/document-owner'
import { formatOf } from '~~/layers/documents/constants/document-format'
import { entity } from '~~/layers/shared/theme/tokens'

const props = defineProps<{
  document: Document
  canManage?: boolean
  /** Arrived from a note line: that note opens expanded, the others stay closed. */
  expandNoteId?: string
}>()
const emit = defineEmits<{ edit: [], remove: [] }>()

const visible = defineModel<boolean>('visible', { default: false })

const { formatDateTime, timeAgo, formatBytes } = useAppFormatters()

const owner = computed(() => documentOwner(props.document))
const format = computed(() => formatOf(props.document.contentType))
const href = computed(() => contentUrl(props.document.id))

/**
 * The notes this document is attached to, newest first. Which open: the one the reader arrived from, else a
 * lone note (nothing to choose between), else none — a list of headers is the overview.
 */
const notes = computed(() => props.document.notes ?? [])
function noteOpen(id: string): boolean {
  if (props.expandNoteId) return props.expandNoteId === id
  return notes.value.length === 1
}
</script>

<template>
  <UModal
    v-model:open="visible"
    :title="document.title"
    class="sm:max-w-[46rem]"
    :content="keepOpenOnOutsideClick"
  >
    <template #body>
      <div class="space-y-4">
        <DocumentPreview :document="document" />

        <p v-if="document.description" class="whitespace-pre-line text-[13px] leading-relaxed text-surface-600 dark:text-surface-400">
          {{ document.description }}
        </p>

        <!-- Metadata. The type takes the DOCUMENTS module colour; the owner takes
             its OWN module's, so the two chips never claim the same thing. -->
        <dl class="grid grid-cols-1 gap-x-6 gap-y-3 border-t border-surface-100 pt-4 sm:grid-cols-2 dark:border-surface-700">
          <div>
            <dt class="text-2xs font-semibold uppercase tracking-wide text-surface-400">Type</dt>
            <dd class="mt-1">
              <span class="inline-flex items-center px-2 py-0.5 text-2xs font-medium" :class="entity.documents">
                {{ document.documentType.name }}
              </span>
            </dd>
          </div>

          <div>
            <dt class="text-2xs font-semibold uppercase tracking-wide text-surface-400">Related to</dt>
            <dd class="mt-1">
              <NuxtLink
                v-if="owner"
                :to="owner.to"
                class="inline-flex items-center gap-1.5 px-2 py-0.5 text-2xs font-medium transition hover:brightness-95 dark:hover:brightness-110"
                :class="owner.classes"
              >
                <UIcon :name="owner.icon" class="text-[10px]" />
                {{ owner.name }}
              </NuxtLink>
              <span v-else class="text-[13px] text-surface-400">—</span>
            </dd>
          </div>

          <div>
            <dt class="text-2xs font-semibold uppercase tracking-wide text-surface-400">Uploaded by</dt>
            <dd class="mt-1 text-[13px] text-surface-700 dark:text-surface-300">
              {{ document.uploadedBy.name }}
              <span class="text-surface-400">· {{ timeAgo(document.createdOnUtc) }}</span>
            </dd>
          </div>

          <div>
            <dt class="text-2xs font-semibold uppercase tracking-wide text-surface-400">File</dt>
            <dd class="mt-1 text-[13px] text-surface-700 dark:text-surface-300">
              {{ formatBytes(document.sizeBytes) }}
              <span class="text-surface-400">· {{ format.label }}</span>
            </dd>
          </div>

          <div>
            <dt class="text-2xs font-semibold uppercase tracking-wide text-surface-400">Created</dt>
            <dd class="mt-1 text-[13px] tabular-nums text-surface-700 dark:text-surface-300">
              {{ formatDateTime(document.createdOnUtc) }}
            </dd>
          </div>

          <div v-if="document.lastModifiedOnUtc">
            <dt class="text-2xs font-semibold uppercase tracking-wide text-surface-400">Last modified</dt>
            <dd class="mt-1 text-[13px] tabular-nums text-surface-700 dark:text-surface-300">
              {{ formatDateTime(document.lastModifiedOnUtc) }}
            </dd>
          </div>

          <!-- Full width: a document can carry several, and a half column would wrap them into a stack. -->
          <div v-if="document.tags.length" data-test="document-tags" class="sm:col-span-2">
            <dt class="text-2xs font-semibold uppercase tracking-wide text-surface-400">Tags</dt>
            <dd class="mt-1">
              <TagChips :tags="document.tags" />
            </dd>
          </div>
        </dl>

        <!-- ON NOTES: what was said about this document. Native <details>, one per note, so several can be open
             at once and the browser handles the toggle and its keyboard. -->
        <section v-if="notes.length" data-testid="document-notes" class="border-t border-surface-100 pt-4 dark:border-surface-700">
          <p class="mb-2 text-2xs font-semibold uppercase tracking-wide text-surface-400">On notes</p>
          <div class="divide-y divide-surface-100 border border-surface-200 dark:divide-surface-700 dark:border-surface-700">
            <details
              v-for="n in notes"
              :key="`${document.id}:${expandNoteId ?? ''}:${n.id}`"
              data-testid="document-note-item"
              :data-note-id="n.id"
              :open="noteOpen(n.id)"
              class="group"
            >
              <summary class="flex cursor-pointer list-none items-center gap-2 px-3 py-2 text-xs">
                <UIcon name="i-lucide-chevron-right" class="shrink-0 text-surface-400 transition group-open:rotate-90" />
                <span class="shrink-0 font-medium text-surface-700 dark:text-surface-300">{{ n.author.name }}</span>
                <span class="shrink-0 text-surface-400">· {{ timeAgo(n.createdOnUtc) }}</span>
                <span class="truncate text-surface-500 group-open:hidden dark:text-surface-400">{{ n.body }}</span>
              </summary>
              <div class="space-y-2 px-3 pb-3 pl-8">
                <p class="whitespace-pre-line text-[13px] leading-relaxed text-surface-600 dark:text-surface-400">{{ n.body }}</p>
                <TagChips :tags="n.tags" />
              </div>
            </details>
          </div>
        </section>
      </div>

      <!--
        DOWNLOAD IS NOT A MANAGE ACTION; Edit and Delete are. So the footer carries
        two gates rather than one, and the spacer holds `justify-between` open when
        Delete is hidden and download alone remains on the right.

        The API gates a document's content on `documents.read`, deliberately: "a
        document's bytes are the document — being able to see that a signed MoU
        exists, and being able to read it, are not usefully separable rights"
        (`SrmPermissions.Documents`). Gating the control on manage would not have
        enforced that narrower right, only implied it: the reader can still reach
        the content route, and the image preview above does exactly that, pointing
        an <img> at it. A control that hides what it cannot withhold teaches the
        wrong boundary to everyone reading the screen.
      -->
    </template>
    <template #footer>
      <div class="flex w-full items-center justify-between gap-2">
        <!-- Delete on the left, away from the confirming actions. Offered to
             ANYONE with manage, regardless of who uploaded — see the page. -->
        <UButton
          v-if="canManage"
          color="error"
          variant="ghost"
          label="Delete"
          icon="i-lucide-trash-2"
          @click="emit('remove')"
        />
        <!-- Holds the row apart when Delete is absent, so download stays right. -->
        <span v-else />

        <div class="flex items-center gap-2">
          <UButton
            v-if="canManage"
            color="neutral"
            variant="outline"
            label="Edit"
            icon="i-lucide-pencil"
            @click="emit('edit')"
          />
          <a
            :href="href"
            :download="document.originalFileName"
            class="inline-flex items-center gap-1.5 bg-primary px-3 py-1.5 text-[13px] font-medium text-inverted transition hover:bg-primary/90"
          >
            <UIcon name="i-lucide-download" class="text-2xs" />
            Download
          </a>
        </div>
      </div>
    </template>
  </UModal>
</template>
