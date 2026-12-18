<script setup lang="ts">
/**
 * DocumentNotesCell — the Notes column of the document tables: one line per note the document is attached to,
 * newest first (the order the API returns). Author and when, then the body cut to one line; the whole body on
 * hover. A dash when no note carries it — or when the reader cannot read notes, which the API answers the same.
 */
import type { DocumentNote } from '~~/layers/documents/types/document'

defineProps<{ notes: DocumentNote[] }>()

const { timeAgo } = useAppFormatters()
</script>

<template>
  <span v-if="!notes.length" class="text-surface-400">—</span>
  <div v-else data-testid="document-notes-cell" class="flex max-w-[18rem] flex-col gap-1">
    <div v-for="n in notes" :key="n.id" data-testid="document-note-line" class="min-w-0">
      <p class="truncate text-2xs text-surface-400">
        <span class="font-medium text-surface-600 dark:text-surface-300">{{ n.author.name }}</span>
        · {{ timeAgo(n.createdOnUtc) }}
      </p>
      <UTooltip :text="n.body" :content="{ side: 'top' }">
        <p class="truncate text-xs text-surface-700 dark:text-surface-300">{{ n.body }}</p>
      </UTooltip>
    </div>
  </div>
</template>
