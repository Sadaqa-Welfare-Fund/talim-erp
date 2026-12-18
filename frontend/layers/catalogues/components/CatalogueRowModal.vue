<script setup lang="ts">
/**
 * CatalogueRowModal — add rows to a catalogue, or rename one.
 *
 * ONE DIALOG, THREE SHAPES. Eleven catalogues take three bodies — a name alone,
 * a name and a description, a name and a three-letter code — so eleven forms
 * would be ten copies of the same two fields. The shape and the field limits
 * come from the registry, because they are DATA about each catalogue rather than
 * structure.
 *
 * ONE ROW OR MANY, and the same component for both. Adding holds a LIST of
 * drafts; editing pins it at one, because `PUT` addresses one id. Two dialogs
 * would have duplicated the three-shape rendering and every length rule with it.
 *
 * ROWS RATHER THAN A PASTED LIST. Rows are the only input that works identically
 * across all three shapes: a description cannot live one-per-line, and a name
 * with a code would need an invented separator to teach on screen. Enter on the
 * last field adds the next row, which is the speed a paste box was going to buy.
 *
 * DOES NOT WRITE. It emits a payload and the page persists it, the shape
 * `documents-module` settled on: the surface owns the store, the form owns the
 * fields. The page also owns `visible`, so a refused save can keep the draft.
 *
 * A DIALOG RATHER THAN INLINE EDITING, and that is the debatable call on this
 * screen. A row is one to three short fields, so a modal to fix a typo is real
 * ceremony — this is the one place in the app where inline would pay. It still
 * does not get it: every create and edit here is a dialog, and inline brings
 * per-row dirty state, escape-to-cancel and a second place for validation to
 * live. The argument would be different with fifty rows instead of six.
 */
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import type { RowFormShape } from '~~/layers/catalogues/constants/catalogue-registry'
import { CODE_PATTERN } from '~~/layers/catalogues/constants/catalogue-registry'
import type { CatalogueRow, CreateCatalogueRow } from '~~/layers/catalogues/types/catalogue-admin'

const props = withDefaults(
  defineProps<{
    catalogue: RowFormShape
    /** The row being renamed, or nothing when adding. */
    row?: CatalogueRow | null
    /** The rows already in the catalogue, for the duplicate check. */
    existing?: CatalogueRow[]
    saving?: boolean
    /**
     * The first row's name when ADDING — the search a form field had typed when its caller asked to add the
     * missing row. Ignored when renaming.
     */
    initialName?: string
    /**
     * Overrides the derived title, for a caller whose rows the catalogue label
     * does not name — criteria added from a partner's Assessment tab are "criteria
     * to NGO", not "partner types".
     */
    title?: string
  }>(),
  { row: null, existing: () => [], saving: false, initialName: '', title: undefined },
)

/**
 * Always a LIST, even when editing. The page reads `payloads[0]` for a rename
 * rather than the two events branching on mode — the dialog knows how many rows
 * it collected, and the page knows which call to make.
 */
const emit = defineEmits<{
  submit: [payloads: CreateCatalogueRow[]]
}>()

const visible = defineModel<boolean>('visible', { default: false })

// Full screen on a phone, confirm pinned to the bottom — see usePhoneSheet.
const { phone, sheet, confirm } = usePhoneSheet()

interface Draft {
  /** Stable across removals, so Vue keys rows by identity and not by index. */
  uid: number
  name: string
  description: string
  code: string
}
type DraftErrors = { name?: string, code?: string }

let nextUid = 0
function blankDraft(): Draft {
  return { uid: nextUid++, name: '', description: '', code: '' }
}

const drafts = ref<Draft[]>([blankDraft()])
const errors = ref<Record<number, DraftErrors>>({})

const isEdit = computed(() => !!props.row)

const dialogTitle = computed(() =>
  props.title
  ?? (isEdit.value
    ? `Edit ${props.catalogue.label.toLowerCase().replace(/s$/, '')}`
    : `Add to ${props.catalogue.label.toLowerCase()}`),
)
const hasDescription = computed(() => props.catalogue.shape === 'name+description')
const hasCode = computed(() => props.catalogue.shape === 'name+code')

/**
 * Blank rows are DROPPED rather than refused. A trailing empty row is how
 * someone leaves the form, not a mistake they made — refusing it would turn the
 * ordinary way of finishing into an error message.
 */
function isBlank(d: Draft): boolean {
  return !d.name.trim() && !d.code.trim() && !d.description.trim()
}
const filled = computed(() => drafts.value.filter((d) => !isBlank(d)))

/** What the submit button counts. Edit says `Save Changes` and counts nothing. */
const submitLabel = computed(() => {
  if (isEdit.value) return 'Save Changes'
  const n = filled.value.length
  return n > 1 ? `Add ${n}` : 'Add'
})

/**
 * Seeded on every open rather than once on mount: one dialog instance serves
 * whichever row was activated, and a draft left from the previous row would be
 * the worst possible default.
 */
function onShow() {
  drafts.value = [
    props.row
      ? {
          uid: nextUid++,
          name: props.row.name,
          description: props.row.description ?? '',
          code: props.row.code ?? '',
        }
      : { ...blankDraft(), name: props.initialName.trim() },
  ]
  errors.value = {}
}

function addRow() {
  drafts.value.push(blankDraft())
}

/**
 * The last row cannot be removed — an empty dialog offers nothing to submit, and
 * "clear this row" is what the fields themselves are for.
 */
function removeRow(uid: number) {
  if (drafts.value.length <= 1) return
  drafts.value = drafts.value.filter((d) => d.uid !== uid)
  // Rebuilt rather than deleted from: an error left under a removed row's uid
  // would reappear if that uid were ever reused.
  const { [uid]: _removed, ...rest } = errors.value
  errors.value = rest
}

/**
 * Enter moves on rather than submitting: on the last row it adds the next one,
 * which is the whole keyboard path for entering a list. Submitting on Enter
 * would send a draft mid-typing.
 */
function onEnter(index: number) {
  if (isEdit.value) return onSubmit()
  if (index === drafts.value.length - 1) addRow()
}

/**
 * Names already in the catalogue, lowercased.
 *
 * NOT CONSULTED FOR CURRENCIES. Alone among the catalogues they carry no unique
 * index on the name — two currencies may both be called "Dollar" with different
 * codes — so a check there would refuse what the server accepts. `nameIsUnique`
 * records which is which.
 *
 * The row being renamed is excluded, or saving it unchanged would collide with
 * itself.
 */
const takenNames = computed(() => {
  if (!props.catalogue.nameIsUnique) return new Set<string>()
  return new Set(
    props.existing
      .filter((r) => r.id !== props.row?.id)
      .map((r) => r.name.trim().toLowerCase()),
  )
})

function validate(): boolean {
  const all: Record<number, DraftErrors> = {}
  // Rows already seen in THIS draft, so the second occurrence is the one flagged.
  const seen = new Set<string>()

  for (const d of filled.value) {
    const e: DraftErrors = {}
    const name = d.name.trim()
    const lower = name.toLowerCase()

    if (!name) e.name = 'A name is required'
    else if (name.length > props.catalogue.nameMax) e.name = `At most ${props.catalogue.nameMax} characters`
    else if (props.catalogue.nameIsUnique && seen.has(lower)) e.name = 'Repeated in this list'
    else if (takenNames.value.has(lower)) e.name = 'Already in this catalogue'

    if (hasCode.value) {
      // The server's own rule, applied here so a two-letter code is refused
      // instantly rather than round-tripped for.
      if (!CODE_PATTERN.test(d.code.trim())) e.code = 'Exactly three letters'
    }

    seen.add(lower)
    if (Object.keys(e).length) all[d.uid] = e
  }

  errors.value = all
  return Object.keys(all).length === 0
}

function toPayload(d: Draft): CreateCatalogueRow {
  return {
    name: d.name.trim(),
    // Sent only for the shape that has it, and empty becomes null — the API
    // models absence as null, and the endpoint CLEARS a description that is
    // omitted, so a rename must carry it either way.
    ...(hasDescription.value ? { description: d.description.trim() || null } : {}),
    ...(hasCode.value ? { code: d.code.trim().toUpperCase() } : {}),
  }
}

/**
 * ALL OR NOTHING. One invalid row stops the whole submit, rather than sending
 * the valid ones — a partial send would leave the dialog explaining which half
 * of it arrived.
 */
function onSubmit() {
  if (props.saving || !filled.value.length || !validate()) return

  emit('submit', filled.value.map(toPayload))
  // Deliberately does not close: the page closes on success and leaves this open
  // on a refusal, so the draft survives a name that was already taken.
}
</script>

<template>
  <UModal
    v-model:open="visible"
    :title="dialogTitle"
    v-bind="sheet"
    :class="hasDescription ? 'sm:max-w-[34rem]' : 'sm:max-w-[30rem]'"
    :content="keepOpenOnOutsideClick"
    @enter="onShow"
  >
    <template #body>
      <form class="space-y-4" @submit.prevent="onSubmit">
        <div
          v-for="(draft, index) in drafts"
          :key="draft.uid"
          class="flex items-start gap-2"
          :class="!isEdit && drafts.length > 1
            ? ' border border-surface-100 p-3 dark:border-surface-700'
            : ''"
        >
          <div class="min-w-0 flex-1 space-y-3">
            <div class="flex items-start gap-3">
              <div class="flex min-w-0 flex-1 flex-col gap-1">
                <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Name *</label>
                <UInput
                  v-model="draft.name"
                  :maxlength="catalogue.nameMax"
                  :color="errors[draft.uid]?.name ? 'error' : undefined"
                  :highlight="!!errors[draft.uid]?.name"
                  :autofocus="index === 0"
                  @keydown.enter.prevent="onEnter(index)"
                />
                <small v-if="errors[draft.uid]?.name" class="text-rose-500">
                  {{ errors[draft.uid]?.name }}
                </small>
              </div>

              <div v-if="hasCode" class="flex flex-col gap-1">
                <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Code *</label>
                <UInput
                  v-model="draft.code"
                  maxlength="3"
                  class="w-24"
                  :ui="{ base: 'font-mono uppercase' }"
                  :color="errors[draft.uid]?.code ? 'error' : undefined"
                  :highlight="!!errors[draft.uid]?.code"
                  placeholder="KEN"
                  @keydown.enter.prevent="onEnter(index)"
                />
                <small v-if="errors[draft.uid]?.code" class="text-rose-500">
                  {{ errors[draft.uid]?.code }}
                </small>
                <small v-else-if="index === 0" class="text-surface-400">Three letters.</small>
              </div>
            </div>

            <div v-if="hasDescription" class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Description</label>
              <UTextarea
                v-model="draft.description"
                :rows="2"
                autoresize
                :maxlength="catalogue.descriptionMax"
              />
              <span class="self-end text-2xs tabular-nums text-surface-400">
                {{ draft.description.length }} / {{ catalogue.descriptionMax }}
              </span>
              <!-- The endpoint replaces every field, so an emptied description is a
                   real edit rather than a no-op. Not guessable; said out loud. -->
              <p v-if="isEdit" class="text-2xs text-surface-400">
                Clearing this removes the description.
              </p>
            </div>
          </div>

          <!-- Only once there is something to remove. A remove control beside the
               single row of an empty dialog does nothing and says otherwise. -->
          <UTooltip v-if="!isEdit && drafts.length > 1" text="Remove" :content="{ side: 'top' }">
            <UButton
              icon="i-lucide-x"
              color="neutral"
              variant="ghost"
              square
              aria-label="Remove Row"
              class="mt-5 shrink-0"
              @click="removeRow(draft.uid)"
            />
          </UTooltip>
        </div>

        <UButton
          v-if="!isEdit"
          variant="ghost"
          label="Add Another"
          icon="i-lucide-plus"
          @click="addRow"
        />
      </form>
    </template>
    <template #footer>
      <UButton v-if="!phone" color="neutral" variant="ghost" label="Cancel" @click="visible = false" />
      <UButton
        v-bind="confirm"
        :label="submitLabel"
        icon="i-lucide-check"
        :disabled="!filled.length"
        :loading="saving"
        @click="onSubmit"
      />
    </template>
  </UModal>
</template>
