<script setup lang="ts">
/**
 * NoteEntry — one note, as it appears in any notes feed.
 *
 * THE APP'S FIRST SHARED ROW COMPONENT, and that is a departure worth naming.
 * No `*Row.vue` or `*Entry.vue` exists anywhere else; every list renders its rows
 * inline. This one is extracted because it has TWO consumers — the panel embedded
 * in five detail pages, and the global `/notes` feed — and the markup is forty
 * lines. Two copies means two places to fix an avatar size.
 *
 * The app does practise deliberate duplication, but the rule it wrote down
 * (`types/note.ts`, from `access.ts`) is about crossing LAYERS: each layer owns
 * the shape of the references it reads. Two components inside `layers/notes`
 * rendering the same object is not that case.
 *
 * NOT A TABLE ROW and not a timeline entry. A note is prose up to two thousand
 * characters with an author and a time — the row shape follows
 * `PartnerContactsPanel` (initials avatar left, primary line beside it, secondary
 * content beneath), and the caller supplies the divider between entries. A
 * timeline's connector would assert that one note led to the next; they are
 * independent observations that happen to be ordered by time.
 *
 * `showOwner` is off by default. In a panel the owner IS the page you are
 * standing on, so repeating it on every entry is noise; in the global feed it is
 * the one field every entry must carry.
 *
 * TWO LINKS, where the owner chip used to say it was the only one. The
 * follow-up chip is the second, and it differs from the first in a way worth
 * knowing: it is CONDITIONAL. The owner chip always navigates — the caller is
 * already reading the note, so they can reach what it is about. The follow-up
 * points at a TASK, a resource with its own permission, so it links only for a
 * caller who holds `srm:tasks.read` and otherwise renders identically without
 * navigating. That is the rule the interaction feed already applies, for the
 * same reason: a reader may legitimately learn that something happened to a
 * record they may not open.
 *
 * The entry itself is still not clickable, which is what keeps the prose
 * selectable.
 */
import type { Note, NoteAttachment } from '~~/layers/notes/types/note'
import { contentUrl } from '~~/layers/documents/constants/document-routes'
import { noteOwner } from '~~/layers/notes/constants/note-owner'
import { followUpRoute, noteFollowUp } from '~~/layers/notes/constants/note-follow-up'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'

const props = withDefaults(
  defineProps<{
    note: Note
    /** Whether the caller may retract this note — the owning surface decides. */
    canRetract?: boolean
    /** Name the record this note is about. See the note above. */
    showOwner?: boolean
  }>(),
  { canRetract: false, showOwner: false },
)

const emit = defineEmits<{ retract: [note: Note] }>()

const { formatDateTime, timeAgo, initials } = useAppFormatters()

const DAY_MS = 24 * 60 * 60 * 1000

/**
 * Within a day "3h ago" reads better than a timestamp; past that the date is
 * what makes an entry findable. Both formatters already exist.
 */
const writtenAt = computed(() => {
  const iso = props.note.createdOnUtc
  return Date.now() - new Date(iso).getTime() < DAY_MS ? timeAgo(iso) : formatDateTime(iso)
})

/** Null only for a row whose owner cannot be read — the API returns no such note. */
const owner = computed(() => noteOwner(props.note))

const { canRead } = useSrmAccess()

/** The follow-up's three states — see `note-follow-up.ts`. */
const followUp = computed(() => noteFollowUp(props.note))

/**
 * Whether the follow-up chip navigates.
 *
 * GATED, unlike the owner chip beside it, and this is the app's existing rule
 * rather than a new one: the interaction feed links a subject only for a caller
 * who can read that resource, because a reader may legitimately learn that
 * something happened to a record they are not entitled to open. Without the
 * grant the chip still renders WITH its status — the answer to "was this
 * followed up?" is not the part being withheld.
 */
const followUpLinks = computed(() => followUp.value.kind === 'task' && canRead('tasks'))

/**
 * The attachments row. EVERY attachment shows — no `+N`: a note carries at most ten, and a reader looking for
 * the quote should not have to open anything to find it. On a phone each chip takes its own line, drops the
 * paperclip and the size, and keeps a download target big enough for a thumb.
 */
const attachments = computed(() => props.note.documents ?? [])
const phone = useMediaQuery('(max-width: 767.98px)')
const { formatBytes } = useAppFormatters()
const opened = ref<NoteAttachment | null>(null)
const dialogOpen = computed({
  get: () => opened.value !== null,
  set: (v: boolean) => { if (!v) opened.value = null },
})
</script>

<template>
  <div class="flex items-start gap-2.5 py-4">
    <!-- Initials, sized and toned as `PartnerContactsPanel` does its contact
         avatars. -->
    <div
      class="flex h-7 w-7 shrink-0 items-center justify-center rounded-full ledger-round bg-primary-500/10 text-2xs font-bold text-primary-600 dark:text-primary-400"
    >
      {{ initials(note.author.name) }}
    </div>

    <div class="min-w-0 flex-1">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <p class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">
          {{ note.author.name }}
          <span class="ml-1 text-2xs font-normal tabular-nums text-surface-400">
            {{ writtenAt }}
          </span>
          <!-- Beside the timestamp, where the eye already is when scanning a
               feed. A BADGE and not a treatment of the whole row: a feed where
               some rows shout is harder to read than one where none does, and
               this line already carries the owner chip and the retract control
               on its right. Rose because an incident is the one thing here with
               a semantic reading — unlike the owner chip's palette, which is
               categorical. -->
          <span
            v-if="note.isIncident"
            class="ml-1.5 inline-flex items-center gap-1 px-1.5 py-0.5 align-middle text-[10px] font-semibold uppercase tracking-wide text-rose-600 ring-1 ring-rose-200 dark:text-rose-400 dark:ring-rose-900/60"
          >
            <UIcon name="i-lucide-triangle-alert" class="text-[9px]" />
            Incident
          </span>
        </p>

        <div class="flex shrink-0 items-center gap-1">
          <!-- The owner chip. It was the only link on an entry until the
               follow-up chip below joined it; the entry itself is still not
               clickable, which is what leaves the prose selectable. Notes have
               no detail route — the list already carries the whole record.
               This one always navigates, unlike the follow-up's, because a
               caller reading the note can reach what the note is about. -->
          <!-- Tinted by KIND, from the theme's `entity` palette — the same
               colour the counts card for that kind carries, so the hue alone
               says partner / campaign / project / contact / task without
               reading the label. Categorical, never semantic: none of these
               hues is green, amber, rose or sky. -->
          <NuxtLink
            v-if="showOwner && owner"
            :to="owner.to"
            class="flex items-center gap-1.5 px-2 py-0.5 text-2xs font-medium transition hover:brightness-95 dark:hover:brightness-110"
            :class="owner.classes"
          >
            <UIcon :name="owner.icon" class="text-[10px]" />
            <span class="max-w-[14rem] truncate">{{ owner.name }}</span>
          </NuxtLink>
          <!-- Unreachable through the API, which refuses a note with no owner.
               Kept so a row that somehow carries none still reads as a note
               rather than as an entry with a blank where its record goes. -->
          <span
            v-else-if="showOwner"
            class="bg-surface-100 px-2 py-0.5 text-2xs text-surface-400 dark:bg-surface-700"
          >
            Not linked
          </span>

          <!-- Only your own: the server refuses anyone else's with a 403, so
               offering it would produce a refusal you could be spared. The note
               itself stays readable either way. -->
          <UTooltip v-if="canRetract" text="Retract" :content="{ side: 'top' }">
            <UButton
              icon="i-lucide-trash-2"
              color="error"
              variant="ghost"
              square
              aria-label="Retract Note"
              @click="emit('retract', note)"
            />
          </UTooltip>
        </div>
      </div>

      <!-- Prose: a readable measure rather than the container's full width, and
           the line breaks the author typed. Never truncated — there is no detail
           page to open for the rest. -->
      <p class="mt-0.5 max-w-prose whitespace-pre-line text-[13px] leading-relaxed text-surface-600 dark:text-surface-400">
        {{ note.body }}
      </p>

      <!-- Tags, under the prose: what the note was filed under. Only when it carries any. -->
      <div v-if="note.tags.length" data-test="note-tags" class="mt-2">
        <TagChips :tags="note.tags" />
      </div>

      <!-- Attachments, after the tags: the documents written with the note, in the order they were attached.
           Bordered on a white surface so they never read as tags. The chip body opens the attachment; the arrow
           downloads it straight away. -->
      <div
        v-if="attachments.length"
        data-testid="note-attachments"
        class="mt-2 flex gap-1.5"
        :class="phone ? 'flex-col' : 'flex-wrap items-center'"
      >
        <UIcon
          v-if="!phone"
          data-testid="note-attachments-clip"
          name="i-lucide-paperclip"
          class="text-xs text-surface-400"
        />
        <div
          v-for="doc in attachments"
          :key="doc.id"
          data-testid="note-attachment"
          class="inline-flex min-w-0 items-center border border-surface-200 bg-white text-2xs dark:border-surface-700 dark:bg-surface-900"
          :class="phone ? 'w-full' : 'max-w-xs'"
        >
          <button
            type="button"
            data-testid="note-attachment-open"
            class="flex min-w-0 flex-1 items-center gap-1.5 px-2 py-1 text-left font-medium text-surface-700 transition hover:bg-surface-50 dark:text-surface-300 dark:hover:bg-surface-800"
            :aria-label="`Open ${doc.title}`"
            @click="opened = doc"
          >
            <DocumentThumb :document="doc" size="xs" />
            <span data-testid="note-attachment-title" class="truncate">{{ doc.title }}</span>
            <span v-if="!phone" class="shrink-0 font-normal tabular-nums text-surface-400">{{ formatBytes(doc.sizeBytes) }}</span>
          </button>
          <a
            :href="contentUrl(doc.id)"
            :download="doc.originalFileName"
            :aria-label="`Download ${doc.title}`"
            class="flex shrink-0 items-center justify-center border-l border-surface-200 text-surface-500 transition hover:bg-surface-50 hover:text-surface-700 dark:border-surface-700 dark:hover:bg-surface-800"
            :class="phone ? 'h-8 w-8' : 'h-6 w-6'"
          >
            <UIcon name="i-lucide-download" class="text-xs" />
          </a>
        </div>
      </div>

      <!-- The follow-up, under the prose rather than on the author line: it is a
           consequence of the note, so it reads after it. -->
      <div v-if="followUp.kind !== 'none'" class="mt-2">
        <!-- Live, and the reader may open it. THE SECOND LINK ON AN ENTRY —
             see the header note. -->
        <NuxtLink
          v-if="followUp.kind === 'task' && followUpLinks"
          :to="followUpRoute(followUp.id)"
          class="inline-flex max-w-full items-center gap-1.5 bg-surface-100 px-2 py-1 text-2xs font-medium text-surface-600 transition hover:brightness-95 dark:bg-surface-700 dark:text-surface-300 dark:hover:brightness-110"
        >
          <UIcon name="i-lucide-square-check" class="text-[10px]" />
          <span class="truncate">{{ followUp.title }}</span>
          <span class="text-surface-400">·</span>
          <span>{{ followUp.status }}</span>
        </NuxtLink>

        <!-- Live, but the reader cannot open tasks. Same content, no navigation:
             what is withheld is the task, not the answer to whether the note was
             followed up. -->
        <span
          v-else-if="followUp.kind === 'task'"
          class="inline-flex max-w-full items-center gap-1.5 bg-surface-100 px-2 py-1 text-2xs font-medium text-surface-500 dark:bg-surface-700 dark:text-surface-400"
        >
          <UIcon name="i-lucide-square-check" class="text-[10px]" />
          <span class="truncate">{{ followUp.title }}</span>
          <span class="text-surface-400">·</span>
          <span>{{ followUp.status }}</span>
        </span>

        <!-- Required, with no task carrying it. NOT rendered as "no follow-up":
             the flag is what this note recorded when it was written, and saying
             nothing here would rewrite it. No status and no link, because there
             is nothing to state and nowhere to go. -->
        <span
          v-else
          class="inline-flex items-center gap-1.5 bg-surface-100 px-2 py-1 text-2xs font-medium text-surface-500 dark:bg-surface-700 dark:text-surface-400"
        >
          <UIcon name="i-lucide-flag" class="text-[10px]" />
          Follow-up required
        </span>
      </div>
    </div>

    <NoteAttachmentDialog v-if="attachments.length" v-model:open="dialogOpen" :attachment="opened" />
  </div>
</template>
