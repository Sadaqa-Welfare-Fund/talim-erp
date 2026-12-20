<script setup lang="ts">
/**
 * NoteCreateModal — write a note from a modal, without leaving the page.
 *
 * Follows `TaskCreateModal` / `ProjectCreateModal`: reset on `@enter`, a submit
 * that KEEPS THE DRAFT on failure, and no navigation on success — the opener
 * refreshes its own feed.
 *
 * TWO MODES, the shape `TaskCreateModal` set:
 *
 *   LOCKED — given `ownerKind` + `ownerId`, the owner is shown as a read-only
 *   banner and forced into the payload. How the five panels use it: there the
 *   owner is the page you are standing on, so a picker would ask a question
 *   already answered.
 *
 *   OPEN — given neither, `NoteOwnerPicker` asks for the kind and the record.
 *   How `/notes` uses it, where there is no owner to inherit.
 *
 * ONE MODAL, NOT TWO. The body limit, the empty-body guard and the
 * draft-preserving failure path are identical in both modes; two files would be
 * two places to keep them in step.
 *
 * TAKES `ownerKind` + `ownerId`, not the eight optional owner props
 * `TaskCreateModal` carries. That modal serves four sibling panels, each knowing
 * only its own owner. This one is opened by a single parameterised panel that
 * already holds both values, so passing them through is one line — widening to
 * ten optionals would reintroduce the "which one is set?" question the notes
 * layer had already answered.
 *
 * TWO VALIDATION STYLES, and the inconsistency is the point. The body keeps the
 * submit DISABLED while empty — an empty textarea explains its own dead button.
 * The follow-up fields leave it ENABLED and report per-field errors on submit,
 * scrolling to the first — four blank fields do not explain a dead button, and a
 * control that refuses without saying why is the worst of the options. That is
 * `TaskCreateModal`'s pattern, for these same five fields.
 *
 * NOT GATED ON TASK PERMISSIONS, even though a follow-up creates a task. The
 * endpoint requires only `srm:notes.manage`, so hiding the checkbox would assert
 * a rule the server does not enforce — the mistake the task-owner refusal avoids
 * by living in the validator rather than in a disabled control.
 *
 * THE WRITE PATH DIFFERS BY MODE, and that is not incidental. Locked writes
 * through the PANEL store, which reloads the record's feed; open writes through
 * the LIST store, which reloads the filtered page. Routing both through one
 * store would leave the other surface stale — see the note in
 * `useNotesListStore`.
 */
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import { useNotesPanelStore } from '~~/layers/notes/stores/useNotesPanelStore'
import { useNotesListStore } from '~~/layers/notes/stores/useNotesListStore'
import { NOTE_BODY_MAX, type CreateNoteFollowUp, type Note, type NoteOwnerKind } from '~~/layers/notes/types/note'
import {
  DEFAULT_FOLLOW_UP_PRIORITY,
  INCIDENT_FOLLOW_UP_PRIORITY,
  blankFollowUpForm,
} from '~~/layers/notes/types/note-follow-up-form'
import { NOTE_OWNER_META } from '~~/layers/notes/constants/note-owner'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import type { NoteAttachmentRow } from '~~/layers/notes/types/note-attachment-row'
import { DOCUMENT_OWNER_FIELD, DOCUMENT_TITLE_MAX } from '~~/layers/documents/types/document'
import { type DocumentUploadStatus, uploadEach, uploadSummary } from '~~/layers/documents/constants/document-upload'

const props = defineProps<{
  /** Both or neither: given → locked banner, omitted → the picker. */
  ownerKind?: NoteOwnerKind
  ownerId?: string
  ownerName?: string
}>()
const emit = defineEmits<{ created: [note: Note] }>()

const visible = defineModel<boolean>('visible', { default: false })

// Full screen on a phone, confirm pinned to the bottom — see usePhoneSheet.
const { phone, sheet, confirm } = usePhoneSheet()

const panel = useNotesPanelStore()
const list = useNotesListStore()
const toast = useAppToast()
const cat = useCataloguesStore()

/** Locked when an owner arrived with the props. */
const isLocked = computed(() => !!props.ownerKind && !!props.ownerId)

/**
 * Kind → banner presentation, from the layer's one owner table. Held there
 * rather than here because the same icons are needed by the feed entry's owner
 * chip and the global list's kind picker — three consumers, one table, so the
 * icon someone sees while writing matches the one they see afterwards.
 */
const owner = computed(() => {
  if (!props.ownerKind) return null
  const meta = NOTE_OWNER_META[props.ownerKind]
  return { icon: meta.icon, name: props.ownerName || meta.fallback }
})

const body = ref('')
// Open mode's owner — chosen rather than inherited.
const pickedKind = ref<NoteOwnerKind | null>(null)
const pickedId = ref<string | undefined>(undefined)
const errors = ref<{ kind?: boolean, owner?: boolean }>({})

// ── The two flags, and the follow-up ────────────────────────────────────────

const isIncident = ref(false)
const followUpRequested = ref(false)
/** The note's tags, by id. Chosen here or never: a note is append-only. */
const tags = ref<string[]>([])

// ── Attachments ─────────────────────────────────────────────────────────────

/** The documents the note will carry, in order — see `NoteAttachmentsField`. */
const attachments = ref<NoteAttachmentRow[]>([])
/** One type for every NEW file of the batch; unused when only existing documents are attached. */
const documentTypeId = ref<string | null>(null)
const typeError = ref<string | undefined>(undefined)
/** True while the new files go up, before the note is written. Locks the owner and the field. */
const uploading = ref(false)

/**
 * HELD HERE, NOT IN `NoteFollowUpFields`. The section collapses whenever the
 * caller picks a task as the note's owner, which unmounts those fields — state
 * living inside them would be discarded by a choice made elsewhere in the same
 * form. Keeping it out here is what makes preserve-and-restore possible at all.
 */
const followUp = ref(blankFollowUpForm())
const followUpErrors = ref<Record<string, string>>({})

/**
 * Whether the caller has chosen a priority themselves.
 *
 * The whole point of the flag: until it is set, ticking the incident box may
 * SUGGEST a priority; afterwards it must not touch the field in either
 * direction. A prefill that overwrote a deliberate choice would make an editable
 * control a lie about what will be recorded — and the server does not derive
 * priority from the incident flag, so what the field shows really is what lands.
 */
const priorityTouched = ref(false)

watch(isIncident, (incident) => {
  if (priorityTouched.value) return
  followUp.value.priority = incident ? INCIDENT_FOLLOW_UP_PRIORITY : DEFAULT_FOLLOW_UP_PRIORITY
})

/** The owner the note will attach to, from whichever mode is in play. */
const ownerKind = computed<NoteOwnerKind | null>(() =>
  isLocked.value ? props.ownerKind! : pickedKind.value,
)

/**
 * The record new files are filed against — the note's own. Null until one is chosen in open mode, which is what
 * keeps the attachments field disabled until then.
 */
const attachmentOwner = computed(() => {
  const id = isLocked.value ? props.ownerId : pickedId.value
  return ownerKind.value && id ? { kind: ownerKind.value, id } : null
})

/**
 * The caller, as the follow-up's default assignee.
 *
 * WHY THE AUTHOR. Somebody writing "chase the signed agreement" is usually the
 * person who will chase it, so an empty assignee asks a question whose answer is
 * almost always the one asking. It stays editable; this is a default, not a rule
 * the server knows about.
 *
 * READ FROM `/me`, NOT THE DIRECTORY, and that is what makes it work for
 * everyone. `useMyAccess` already carries the id AND the display name, so no
 * `authz.read` is involved — a caller whose `UserPicker` is disabled for want of
 * directory access still opens with themselves filled in, which is the one
 * assignee they could have named anyway.
 *
 * NULL WHEN THE ACCOUNT IS NOT MIRRORED. `/me` answers 200 with a null id in that
 * case, and the field then opens empty as before rather than seeding nothing
 * under a name.
 */
// Called bare: `useMyAccess` is an auto-import everywhere else in the app, and an
// explicit import here would compile past the mock the tests reach it through.
const me = useMyAccess()
const assigneeSeed = computed(() =>
  me.id.value ? { id: me.id.value, name: me.displayName.value || me.id.value } : null,
)

const hasTaskTypes = computed(() => cat.options('taskType').length > 0)
// The follow-up's type field creates a missing type for a catalogue manager, so an empty catalogue blocks only the
// callers who cannot (`srm:catalogues.manage`, the permission the create endpoint enforces).
const canCreateTaskType = computed(() => me.hasPermission(srmPerm('catalogues', 'manage')))

/**
 * Why a follow-up cannot be requested right now, or null when it can.
 *
 * ONE COMPUTED FOR BOTH CAUSES, so the control has a single disabled path and a
 * single message slot rather than two overlapping conditions.
 *
 * A TASK OWNER is the API's rule, not this modal's. A note attaches to five
 * owner kinds and a task to four — a task cannot own a task — so there is no
 * owner for the follow-up to inherit, and the server refuses the combination.
 * This mirrors that refusal so the caller meets it before submitting; it does
 * not enforce it. In locked mode the answer is fixed at open; in open mode it
 * follows the picker as it changes.
 *
 * AN EMPTY TASK TYPE CATALOGUE disables the follow-up and NOTHING ELSE — and
 * only for a caller without `srm:catalogues.manage`; a manager creates the type
 * in the follow-up's own type field. That is
 * the deliberate difference from `TaskCreateModal`, where an empty catalogue
 * blocks the whole dialog — correctly, because a task cannot exist without a
 * type. A note can, and blocking it would make a missing catalogue entry cost
 * the caller the thing they came here to write.
 */
const followUpBlockedReason = computed<string | null>(() => {
  if (ownerKind.value === 'task') {
    return 'A note about a task cannot have a follow-up — a task cannot own another task'
  }
  if (!hasTaskTypes.value && !canCreateTaskType.value) {
    return 'No task types have been configured yet. One is required to create a follow-up.'
  }
  return null
})

/**
 * Whether the follow-up fields are showing.
 *
 * Requested AND available. When a blocked reason appears the section collapses
 * and `followUp` keeps every value, so choosing a non-task owner again brings
 * the fields back exactly as they were. Clearing them would be silent data loss
 * caused by a choice made elsewhere in the form; refusing the owner change would
 * let a secondary section veto the primary decision.
 */
const followUpOpen = computed(() => followUpRequested.value && !followUpBlockedReason.value)

/** Requested, but withdrawn by a blocker — the case that earns an explanation. */
const followUpWithdrawn = computed(() => followUpRequested.value && !!followUpBlockedReason.value)

const saving = computed(() => (isLocked.value ? panel.saving : list.saving))

/**
 * The BODY's rule only, and deliberately not the follow-up's.
 *
 * An empty textarea explains its own disabled button. Four blank follow-up
 * fields do not, and a control that refuses without saying why is the worst of
 * the options — so those are validated on submit with per-field errors instead,
 * the pattern `TaskCreateModal` already uses for these same five fields. Two
 * validation styles in one dialog, each matched to what it guards.
 */
const canSubmit = computed(() => body.value.trim().length > 0 && !saving.value && !uploading.value)

const bodyInput = ref()

function onShow() {
  body.value = ''
  pickedKind.value = null
  pickedId.value = undefined
  errors.value = {}
  isIncident.value = false
  tags.value = []
  attachments.value = []
  documentTypeId.value = null
  typeError.value = undefined
  uploading.value = false
  followUpRequested.value = false
  followUp.value = blankFollowUpForm()
  // Seeded here rather than in `blankFollowUpForm`, which is a pure shape with no
  // access to who is asking.
  followUp.value.assigneeUserId = assigneeSeed.value?.id
  followUpErrors.value = {}
  priorityTouched.value = false
  // The two catalogues the follow-up fields read, plus the tag field's. Loaded on
  // open rather than on tick, so the blocked reason is right the first time the
  // caller looks at it.
  cat.ensureLoaded(['taskType', 'taskPriority', 'tag', 'documentType'])
  nextTick(() => bodyInput.value?.textareaRef?.focus())
}

function scrollToFirstProblem() {
  document.querySelector('.app-invalid')?.scrollIntoView({ behavior: 'smooth', block: 'center' })
}

/**
 * The follow-up's four required fields, checked only when the section is open.
 * A withdrawn or unrequested follow-up validates vacuously — there is nothing to
 * send, so there is nothing to be wrong.
 */
function followUpValid(): boolean {
  if (!followUpOpen.value) {
    followUpErrors.value = {}
    return true
  }

  const f = followUp.value
  const next: Record<string, string> = {}
  if (!f.title.trim()) next.title = 'A title is required'
  if (!f.taskTypeId) next.taskTypeId = 'A task type is required'
  if (!f.dueAt) next.dueAt = 'A due date is required'
  if (!f.assigneeUserId) next.assigneeUserId = 'An assignee is required'
  if (!f.priority) next.priority = 'A priority is required'

  followUpErrors.value = next
  return Object.keys(next).length === 0
}

/**
 * The follow-up as the endpoint takes it, or undefined.
 *
 * ABSENT MEANS ABSENT: a withdrawn section contributes no key at all, so a
 * collapsed follow-up cannot leak a request the server would refuse. `dueAt`
 * becomes an ISO timestamp here — the one place the picker's `Date` crosses to
 * the wire.
 */
function followUpPayload(): CreateNoteFollowUp | undefined {
  if (!followUpOpen.value) return undefined

  const f = followUp.value
  return {
    title: f.title.trim(),
    dueAt: f.dueAt!.toISOString(),
    taskTypeId: f.taskTypeId!,
    assigneeUserId: f.assigneeUserId!,
    priority: f.priority ?? undefined,
  }
}

/**
 * Open mode only. BOTH halves are required, mirroring the endpoint: a write with
 * no owner draws the same 400 as one with two. Catching it here keeps the note
 * in the composer instead of spending a round trip to be told.
 */
function ownerChosen(): boolean {
  errors.value = { kind: !pickedKind.value, owner: !!pickedKind.value && !pickedId.value }
  return !errors.value.kind && !errors.value.owner
}

/**
 * Every new file needs a title (at most the API's limit) and the batch needs a type. Marks each failing row
 * rather than stopping at the first, so one submit shows every problem.
 */
function attachmentsValid(): boolean {
  let ok = true
  attachments.value = attachments.value.map((r) => {
    if (r.kind !== 'new') return r
    const title = r.title.trim()
    const titleError = !title
      ? 'A title is required'
      : title.length > DOCUMENT_TITLE_MAX ? `At most ${DOCUMENT_TITLE_MAX} characters` : undefined
    if (titleError) ok = false
    return { ...r, titleError }
  })
  const needsType = attachments.value.some(r => r.kind === 'new')
  typeError.value = needsType && !documentTypeId.value ? 'A type is required for new files' : undefined
  return ok && !typeError.value
}

/**
 * Uploads every `new` row against `owner`, one by one, and folds the outcome back into the rows: an uploaded
 * row becomes `existing` (same key, same place), a refused one stays `new` carrying its reason. Returns how many
 * landed, or null when any was refused — the note must not be written then.
 *
 * The statuses are mirrored onto the rows as they change, so the field shows which file is going up.
 */
async function uploadNew(owner: { kind: NoteOwnerKind, id: string }): Promise<number | null> {
  const pending = attachments.value.filter((r): r is Extract<NoteAttachmentRow, { kind: 'new' }> => r.kind === 'new')
  if (!pending.length) return 0

  const statuses = ref<DocumentUploadStatus[]>([])
  const stop = watch(statuses, (now) => {
    attachments.value = attachments.value.map((r) => {
      const i = pending.findIndex(p => p.key === r.key)
      return i >= 0 && r.kind === 'new' && now[i] ? { ...r, status: { ...now[i] } } : r
    })
  }, { deep: true })

  uploading.value = true
  try {
    const outcome = await uploadEach(
      { files: pending.map(r => ({ file: r.file, title: r.title })), documentTypeId: documentTypeId.value!, description: null },
      { field: DOCUMENT_OWNER_FIELD[owner.kind], id: owner.id },
      statuses,
    )
    stop()

    const failedAt = new Map(outcome.failed.map(f => [f.index, f.error]))
    const uploaded = [...outcome.uploaded]
    const replacement = new Map<string, NoteAttachmentRow>()
    pending.forEach((row, i) => {
      const error = failedAt.get(i)
      replacement.set(row.key, error !== undefined
        ? { ...row, status: { state: 'failed', error } }
        : { kind: 'existing', key: row.key, document: uploaded.shift()! })
    })
    attachments.value = attachments.value.map(r => replacement.get(r.key) ?? r)

    if (outcome.failed.length) {
      const summary = uploadSummary(outcome)
      const show = summary.severity === 'error' ? toast.error : toast.warn
      show(summary.summary, summary.detail)
      return null
    }
    return outcome.uploaded.length
  }
  finally {
    stop()
    uploading.value = false
  }
}

async function onSubmit() {
  if (!canSubmit.value) return

  /*
   * BOTH CHECKS RUN BEFORE EITHER BAILS, and the assignments above the `if` are
   * what makes that true — `||` would short-circuit past the second the moment
   * the first failed.
   *
   * This is not tidiness. `ownerChosen` is what ASSIGNS `errors`, so a return
   * placed before it leaves the owner problems uncomputed rather than merely
   * unrendered, and a caller with an empty owner and an empty follow-up title
   * has to submit twice to be told twice. It also decides where the scroll goes:
   * `scrollToFirstProblem` takes the first `.app-invalid` in the document, and
   * `NoteOwnerPicker` sits above `NoteFollowUpFields`, so the combined case is
   * meant to land on the owner.
   *
   * `isLocked` short-circuits the owner check on purpose: a locked note is born
   * attached, `pickedKind` and `pickedId` are never filled, and running the check
   * would raise errors against a picker that is not on screen.
   */
  const followUpOk = followUpValid()
  const ownerOk = isLocked.value || ownerChosen()
  const attachmentsOk = attachmentsValid()

  if (!followUpOk || !ownerOk || !attachmentsOk) {
    nextTick(scrollToFirstProblem)
    return
  }

  // Snapshotted before the first await: the uploads and the note must land on the same record even if the
  // picker could change underneath (it cannot while uploading, but the note write should not depend on that).
  const target = attachmentOwner.value!
  const filed = await uploadNew(target)
  if (filed === null) return

  const options = {
    isIncident: isIncident.value,
    followUp: followUpPayload(),
    tagIds: tags.value,
    // Every row is `existing` by now; their order is the order the note lists them in.
    documentIds: attachments.value.flatMap(r => (r.kind === 'existing' ? [r.document.id] : [])),
  }

  const res = isLocked.value
    ? await panel.create(body.value, options)
    : await list.create(body.value, { kind: target.kind, id: target.id }, options)

  // Keep the draft when the server refuses. Retyping prose is the worst thing a
  // failed request can cost, and useApi already surfaced the reason.
  if (!res.isSuccess) return

  toast.success(filed > 0 ? `Note added · ${filed} ${filed === 1 ? 'document' : 'documents'} filed` : 'Note added')
  emit('created', res.data)
  visible.value = false
}
</script>

<template>
  <UModal
    v-model:open="visible"
    title="New note"
    v-bind="sheet"
    class="sm:max-w-[40rem]"
    :content="keepOpenOnOutsideClick"
    @enter="onShow"
  >
    <template #body>
      <form class="space-y-4" @submit.prevent="onSubmit">
        <!-- LOCKED: the owner as a banner, not a picker — the note is born
             attached, and the banner states what to. -->
        <div
          v-if="isLocked && owner"
          class="flex items-center gap-2 border border-primary-200 bg-primary-50 px-3 py-2.5 text-[13px] dark:border-primary-900/50 dark:bg-primary-950/30"
        >
          <UIcon name="i-lucide-lock" class="text-xs text-primary-500 dark:text-primary-400" />
          <span class="text-surface-500 dark:text-surface-400">Linking to</span>
          <UIcon :name="owner.icon" class="text-xs text-surface-400" />
          <span class="font-semibold text-surface-800 dark:text-surface-200">{{ owner.name }}</span>
        </div>

        <!-- OPEN: ask what it attaches to. -->
        <!-- A fieldset so an upload in flight freezes the picker: the files are going to THIS record. -->
        <fieldset v-else :disabled="uploading" class="contents">
          <NoteOwnerPicker
            v-model:kind="pickedKind"
            v-model:owner-id="pickedId"
            :kind-invalid="!!errors.kind"
            :owner-invalid="!!errors.owner"
          />
        </fieldset>

        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Note *</label>
          <UTextarea
            ref="bodyInput"
            v-model="body"
            :rows="5"
            autoresize
            :maxlength="NOTE_BODY_MAX"
            placeholder="Partner confirmed the extension on today's call…"
          />
          <span class="self-end text-2xs tabular-nums text-surface-400">
            {{ body.length }} / {{ NOTE_BODY_MAX }}
          </span>
        </div>

        <!-- No `initial`: a new note holds no tags, so the field offers active tags only — the same rule the
             server applies (a retired tag is refused on a new assignment). -->
        <CatalogueSelect
          v-model="tags"
          catalogue="tag"
          noun="tag"
          multiple
          label="Tags"
          placeholder="No tags"
        />

        <NoteAttachmentsField
          v-model:rows="attachments"
          v-model:document-type-id="documentTypeId"
          :owner="attachmentOwner"
          :disabled="uploading || saving"
          :type-error="typeError"
        />

        <!-- The two flags. Side by side because they are peers — neither depends
             on the other, and the incident flag's only reach into the follow-up is
             the priority it suggests. -->
        <div class="flex flex-wrap items-center gap-x-6 gap-y-2">
          <div class="flex items-center gap-2">
            <UCheckbox id="note-incident" v-model="isIncident" />
            <label for="note-incident" class="cursor-pointer text-[13px] text-surface-700 dark:text-surface-300">
              Mark as incident
            </label>
          </div>

          <div class="flex items-center gap-2">
            <UCheckbox
              id="note-follow-up"
              v-model="followUpRequested"
              :disabled="!!followUpBlockedReason"
            />
            <label
              for="note-follow-up"
              class="text-[13px]"
              :class="followUpBlockedReason
                ? 'text-surface-400 dark:text-surface-500'
                : 'cursor-pointer text-surface-700 dark:text-surface-300'"
            >
              Follow-up required
            </label>
          </div>
        </div>

        <!-- The reason, stated rather than left to be inferred from a dead
             checkbox. Shown whenever a blocker applies, so a caller who has not
             ticked anything still learns why they cannot. -->
        <p
          v-if="followUpBlockedReason"
          class="-mt-2 text-xs text-amber-600 dark:text-amber-400"
        >
          {{ followUpBlockedReason }}
          <!-- The withdrawal case: fields were filled and are being held, not
               thrown away. Saying so is what stops it reading as data loss. -->
          <span v-if="followUpWithdrawn" class="text-surface-500 dark:text-surface-400">
            What you entered is kept, and returns if you choose another record.
          </span>
        </p>

        <div
          v-if="followUpOpen"
          class="border border-surface-200 p-3 dark:border-surface-700"
        >
          <p class="mb-3 text-xs font-semibold text-surface-700 dark:text-surface-300">
            Follow-up task
          </p>
          <!-- `assignee` is passed as well as being in the model: `UserPicker`
               seeds its display from `initial` at mount and deliberately ignores an
               id pushed in afterwards, so the model alone would put the right id on
               the wire behind an empty-looking control. -->
          <NoteFollowUpFields
            v-model="followUp"
            :errors="followUpErrors"
            :assignee="assigneeSeed"
            @priority-chosen="priorityTouched = true"
          />
        </div>
      </form>
    </template>
    <template #footer>
      <UButton v-if="!phone" color="neutral" variant="ghost" label="Cancel" @click="visible = false" />
      <UButton
        v-bind="confirm"
        label="Add Note"
        icon="i-lucide-check"
        :disabled="!canSubmit"
        :loading="saving || uploading"
        @click="onSubmit"
      />
    </template>
  </UModal>
</template>
