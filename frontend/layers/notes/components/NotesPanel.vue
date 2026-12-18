<script setup lang="ts">
/**
 * NotesPanel — a record's notes, as a dated record.
 *
 * ONE PARAMETERISED COMPONENT for all five owner kinds, unlike the four sibling
 * task panels. Those earned four files by differing in content — each worded its
 * own create-blocked reason. Notes has no such rule, so five files would agree in
 * every line but one loader argument.
 *
 * FIVE, not four: partner, campaign, project, contact — and a task, which is the
 * only owner that itself has an owner. The count is this component's whole
 * justification, so it is worth keeping right.
 *
 * NOT A `<UTimeline>`, though the five audit panels are. A timeline's connector
 * asserts that one entry led to the next: true of `Created → InProgress →
 * Completed`, where the marker also carries the action's TYPE. A note has no type
 * and no progression — notes are independent observations that happen to be
 * ordered by time. The spine drew a relationship that does not exist.
 *
 * The entry itself is `NoteEntry`, shared with the global `/notes` feed — this
 * panel owns the query, the header row and the DIVIDER BETWEEN entries, which
 * stays here because it is a property of the sequence rather than of one note.
 *
 * A HEADER ROW — count on the left, create trigger on the right — matching the
 * task panels that sit beside it in the same tab strips.
 *
 * NO OWNER-STATE GATE, unlike the task panels. A task is future work and is
 * pointless on a closed record; a note is a record of fact and is often most
 * valuable there — "cancelled because the partner withdrew" is written after the
 * cancellation. The API checks no owner state either.
 */
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { useNotesPanelStore } from '~~/layers/notes/stores/useNotesPanelStore'
import type { Note, NoteOwnerKind } from '~~/layers/notes/types/note'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = withDefaults(
  defineProps<{
    ownerKind: NoteOwnerKind
    ownerId: string
    ownerName?: string
    /**
     * Hand creation to the host instead of opening this panel's own modal.
     *
     * FOR A PANEL LIVING INSIDE AN OVERLAY. Stacking a modal on a dialog buries
     * the thing underneath and gives the reader two things to dismiss in the
     * right order. A host that sets this listens for `create-request`, closes
     * whatever it is showing, and opens the create modal itself.
     *
     * Default false, so the five detail strips that mount this panel directly
     * keep opening their own modal exactly as before.
     */
    deferCreate?: boolean
    /**
     * Other records whose notes belong in this feed, keyed by owner kind.
     *
     * HANDED IN, NEVER DISCOVERED. This panel does not know which records relate
     * to which and must not learn: the endpoint ORs across the owner arrays it
     * is given, and `note-api` deliberately withholds that reach from the server
     * — so a panel that went looking for relationships would be inventing it.
     * The host names ids; this forwards them.
     *
     * Default absent, so the four detail pages that show a single record's notes
     * query and render exactly as before.
     *
     * Reading widens; WRITING DOES NOT. The create control stays bound to
     * `ownerKind`/`ownerId` — you are on that record's page, and a note about a
     * related record is written from its own.
     */
    relatedOwners?: Partial<Record<NoteOwnerKind, string[]>>
  }>(),
  { ownerName: undefined, deferCreate: false, relatedOwners: undefined },
)

/** Emitted instead of opening the modal when `deferCreate` is set. */
const emit = defineEmits<{ 'create-request': [] }>()

const notes = useNotesPanelStore()
const confirm = useAppConfirm()
const toast = useAppToast()
const { hasPermission } = useMyAccess()
// The caller's LOCAL user id. Null when the account is not mirrored locally —
// no longer used to BUILD the write (the server takes the author from the
// token), but still what says whether a write can succeed. See below.
const { id: myUserId } = useMyAccess()

const canManage = computed(() => hasPermission(srmPerm('notes', 'manage')))

/**
 * Why a note cannot be written right now, or null when it can. The one case is
 * an account not mirrored locally.
 *
 * THE REASON CHANGED WHEN THE AUTHOR LEFT THE PAYLOAD, and the guard did not.
 * It used to be arithmetic — no local id, no `authorUserId`, nothing to send.
 * The server now takes the author from the token, so there is nothing to build;
 * but it still resolves that token to a local user and REFUSES the write when it
 * cannot ("The author could not be resolved."). Dropping the guard would trade a
 * disabled control that explains itself for a guaranteed 400.
 *
 * NARROWER THAN THE SERVER, knowingly. A caller whose mirror exists but has been
 * DEACTIVATED passes this check and is still refused, by the active-user test
 * one step further in. Covering that needs `isActive` surfaced from
 * `useMyAccess`, which today returns only the id.
 *
 * Disabled-with-a-tooltip is the shape the task panels use for a record that
 * cannot take new work.
 */
const createBlockedReason = computed<string | null>(() =>
  myUserId.value == null
    ? 'Your account is not yet linked to a directory user, so notes cannot be written from it'
    : null,
)

const showCreate = ref(false)

/**
 * Whether the feed can hold more than one record's notes.
 *
 * Drives `NoteEntry`'s owner chip, which is off by default because "in a panel
 * the owner IS the page you are on" — true of every panel until one was given
 * related records. With two kinds in one feed the reader cannot tell a partner's
 * note from its contact's without it, and with one kind it is the page's own
 * title repeated on every row.
 */
const isMixedFeed = computed(() =>
  Object.values(props.relatedOwners ?? {}).some((ids) => ids?.length),
)

onMounted(() => notes.loadForOwner(props.ownerKind, props.ownerId, props.relatedOwners))

// ── Retract ─────────────────────────────────────────────────────────────────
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
  <div>
    <div class="mb-4 flex flex-wrap items-center justify-between gap-3">
      <p class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">
        {{ notes.totalCount }} {{ notes.totalCount === 1 ? 'note' : 'notes' }}
      </p>
      <UTooltip v-if="canManage" :text="createBlockedReason ?? undefined" :content="{ side: 'top' }">
        <UButton
          label="New Note"
          icon="i-lucide-plus"
          :disabled="!!createBlockedReason"
          @click="props.deferCreate ? emit('create-request') : (showCreate = true)"
        />
      </UTooltip>
    </div>

    <!-- Not rendered when the host owns creation: two modals for one act, one
         of them invisible under the other, is how a dismiss lands on the wrong
         one. -->
    <NoteCreateModal
      v-if="canManage && myUserId && !props.deferCreate"
      v-model:visible="showCreate"
      :owner-kind="ownerKind"
      :owner-id="ownerId"
      :owner-name="ownerName"
    />

    <div v-if="notes.loading && !notes.items.length" class="flex justify-center py-12">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <!-- Checked BEFORE the empty state, and that order is the whole point. A read
         that failed leaves no rows, so without this branch the invitation below
         would describe a record nobody has written about — when the truth is that
         its notes did not arrive. Offering the reload also matters: `useApi` has
         toasted the reason, but a toast is gone in seconds and the panel is what
         the reader is still looking at. An alert statement, not the empty
         state's neutral one, so the two cannot be mistaken at a glance. -->
    <AppFailedState
      v-else-if="notes.failed"
      compact
      title="Notes could not be loaded"
      subtitle="The feed for this record did not come back. Nothing has been lost — try again."
      :retrying="notes.loading"
      @retry="notes.loadForOwner(props.ownerKind, props.ownerId, props.relatedOwners)"
    />

    <!-- An empty screen is an invitation to act, not a description of what would
         otherwise be here. -->
    <AppEmptyState
      v-else-if="!notes.items.length"
      compact
      icon="i-lucide-messages-square"
      title="No notes yet"
      subtitle="Record what happened — a call, a visit, a decision."
    />

    <div v-else>
      <ol>
        <li v-for="(note, i) in notes.items" :key="note.id">
          <USeparator v-if="i > 0" class="!my-0" />

          <!-- `show-owner` only when the feed is mixed. In a single-owner panel
               the owner IS the page, so naming it on every entry would be the
               title repeated; once related records share the feed it is the only
               thing telling a partner's note from its contact's. The global feed
               turns it on for the same reason. -->
          <NoteEntry
            :show-owner="isMixedFeed"
            :note="note"
            :can-retract="canManage && isMine(note)"
            @retract="askRetract"
          />
        </li>
      </ol>

      <AppPaginator
        :rows="notes.pageSize"
        :total-records="notes.totalCount"
        :page-number="notes.query.pageNumber"
        @page="notes.setPage($event)"
      />
    </div>
  </div>
</template>
