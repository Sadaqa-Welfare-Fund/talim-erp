<script setup lang="ts">
/**
 * ContactCreateModal — create one or several contacts from inside a partner's
 * screen, without leaving the page.
 *
 * Rows carry the four fields a partner's contact list is built from and nothing
 * more. The repeater IS the quick path: nobody fills in a preferred channel and
 * languages for five people at once, and someone who has one person's full
 * details uses /contacts/new, which offers every field and a partner picker.
 * An earlier revision put a per-contact disclosure here; it was removed before
 * this reached a reviewer, not after.
 *
 * The write model — `FormState`, `blankForm`, `validateContactForm`,
 * `buildContactPayload` — is SHARED with `ContactForm.vue` via
 * `contact-form.ts`, not duplicated. The two forms genuinely agree on what is
 * required and what gets sent; only the presentation differs. The repeater
 * applies those same per-contact rules N times — `rows.map(validateContactForm)`,
 * `rows.map(buildContactPayload)` — rather than inventing its own idea of what
 * a row needs. If a rule ever needs to differ between the two forms, that is
 * the moment to fork `contact-form.ts` per-caller, not to quietly re-duplicate
 * it here.
 *
 * Two modes, driven by whether a partner is supplied:
 *  - WITH `partnerId` → every row is born linked; a read-only banner names the
 *    partner and each row's payload carries that id through `initialForm()`
 *    (no per-row picker — there is nowhere left to put one).
 *  - WITHOUT one → the reusable path, kept for a future generic quick-create.
 *    Today's one caller (`PartnerContactsPanel`) always supplies a partner.
 *
 * On success it does NOT navigate (that is the page form's job): it toasts,
 * emits `created` with the full list, and closes. The opener refreshes its own
 * roster.
 */
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import { useContactStore } from '~~/layers/contacts/stores/useContactStore'
import {
  type Errors,
  type FormState,
  blankForm,
  buildContactPayload,
  validateContactForm,
} from '~~/layers/contacts/constants/contact-form'
import type { ContactDetail } from '~~/layers/contacts/types/contact'

const props = defineProps<{ partnerId?: string, partnerName?: string }>()
const emit = defineEmits<{ created: [contacts: ContactDetail[]] }>()

// `v-model:visible` — the opener owns the flag.
const visible = defineModel<boolean>('visible', { default: false })

// Full screen on a phone, confirm pinned to the bottom — see usePhoneSheet.
const { phone, sheet, confirm } = usePhoneSheet()

const contact = useContactStore()
const toast = useAppToast()

const locked = computed(() => !!props.partnerId)

// The shared blank form, with the link seeded from the supplied partner (the
// generic, unlocked path leaves it undefined, same as the shared default).
// Called once per row — every row inherits the same partner.
function initialForm(): FormState {
  return { ...blankForm(), partnerId: props.partnerId }
}

// `reactive`, not `ref<FormState[]>` — `addRow`/`removeRow`/`onShow` all
// mutate it IN PLACE (`push`/`splice`), never reassign it. Reassigning would
// swap the array identity `v-for` keys off of and remount every input on the
// remaining rows each time the modal opens.
const rows = reactive<FormState[]>([initialForm()])
// Parallel to `rows` by index — `rowErrors[i]` is `validateContactForm(rows[i])`'s
// result, plus (after a failed submit) any server error indexed to that row.
const rowErrors = ref<Errors[]>([{}])
// A message that names no specific row: an unindexed server error, or a
// generic failure with no field dictionary at all. Never silently dropped —
// see `applyServerErrors`.
const formError = ref<string | null>(null)
const submitted = ref(false)

// Mirrors CreateContactCommandValidator.MaxContactsPerRequest. Duplicated rather than shared — no contract
// surface carries it — so a change there has to be made here too. Without it a user can fill in a 51st row and
// only learn of the ceiling by bouncing off the request.
const MAX_ROWS = 50

// The rows container and the add button, so focus moves and DOM queries stay inside THIS modal. A
// document-wide query can land in another open dialog.
const rowsEl = ref<HTMLElement | null>(null)
const addRowEl = ref<{ $el?: HTMLElement } | null>(null)

function addRow() {
  if (rows.length >= MAX_ROWS) return
  rows.push(initialForm())
  rowErrors.value.push({})
  // The user asked for a row in order to type in it. Without this the caret stays on the button they pressed.
  nextTick(() => {
    const inputs = rowsEl.value?.querySelectorAll<HTMLInputElement>('[data-testid="contact-row"] input')
    inputs?.[inputs.length - 1]?.focus()
  })
}

function removeRow(index: number) {
  // Guarded in the template too — the button is not rendered for a single row
  // — but a component that can reach zero rows has no form left, so the guard
  // lives in both places.
  if (rows.length <= 1) return
  rows.splice(index, 1)
  rowErrors.value.splice(index, 1)
  // The button that had focus is gone. Land on the add button, which always exists, rather than letting focus
  // fall back to the document body with nothing announced.
  nextTick(() => addRowEl.value?.$el?.focus())
}

// Live re-validate after the first attempt, same as the page form.
watch(rows, () => { if (submitted.value) validate() }, { deep: true })

// Each open starts clean — a cancelled draft of several rows must not leak
// into the next open. `rows.splice` keeps the array's identity (see above);
// only its contents are replaced.
function onShow() {
  rows.splice(0, rows.length, initialForm())
  rowErrors.value = [{}]
  formError.value = null
  submitted.value = false
  nextTick(() => rowsEl.value?.querySelector<HTMLInputElement>('[data-testid="contact-row"] input')?.focus())
}

// Recomputing row errors is also the right moment to drop a stale form-level
// banner (e.g. a server-reported duplicate email): once the user has changed
// something, the message that named the old input no longer describes it.
function validate(): boolean {
  rowErrors.value = rows.map(validateContactForm)
  formError.value = null
  return rowErrors.value.every((e) => Object.keys(e).length === 0)
}

function scrollToFirstProblem() {
  rowsEl.value?.querySelector('.app-invalid')?.scrollIntoView({ behavior: 'smooth', block: 'center' })
}

// Matches the server's `Contacts[1].Email` shape: group 1 is the row index,
// group 2 is the field, PascalCase as the backend names it.
const INDEXED_ERROR_KEY = /^Contacts\[(\d+)\]\.(.+)$/
// The fields a row actually renders. An indexed error naming anything else — PartnerId, CountryId, LanguageIds
// — has nowhere to land inside the row, so writing it into `rowErrors` stores it where nothing displays it.
const ROW_FIELDS: readonly string[] = ['name', 'jobTitle', 'email', 'phone']

/**
 * Maps `ProblemDetails.errors` (keyed `Contacts[<row>].<Field>`) onto
 * `rowErrors`, lower-camel-casing the field to land on the same keys
 * `validateContactForm` already uses (`Email` -> `email`).
 *
 * A key that does not parse to a row this form actually has — no index, or an
 * index past the last row — is never dropped: its message joins `formError`
 * instead, so a refusal the rows can't place still reaches the user. Same for
 * a failure with no field dictionary at all (a generic 4xx/5xx): the store's
 * own flattened message becomes `formError` wholesale.
 */
function applyServerErrors(errors: Record<string, string[]> | undefined, fallback: string | undefined) {
  if (!errors || Object.keys(errors).length === 0) {
    formError.value = fallback ?? 'Could not create the contacts.'
    return
  }
  const next: Errors[] = rows.map(() => ({}))
  const unmapped: string[] = []
  for (const [key, messages] of Object.entries(errors)) {
    const message = messages.find(Boolean)
    if (!message) continue
    const match = INDEXED_ERROR_KEY.exec(key)
    const index = match ? Number(match[1]) : NaN
    if (match && index >= 0 && index < next.length) {
      const field = match[2]!.charAt(0).toLowerCase() + match[2]!.slice(1)
      if (ROW_FIELDS.includes(field)) {
        next[index]![field] = message
      }
      else {
        // Named by the row number the heading shows, so "Contact 2" in the message
        // and "Contact 2" on screen are the same row.
        unmapped.push(`Contact ${index + 1}: ${message}`)
      }
    }
    else {
      unmapped.push(message)
    }
  }
  rowErrors.value = next
  formError.value = unmapped.length ? unmapped.join(' ') : null
}

async function onSubmit() {
  submitted.value = true
  if (!validate()) {
    await nextTick()
    scrollToFirstProblem()
    return
  }
  // Payload shape comes from `buildContactPayload` (contact-form.ts), applied
  // once per row — same builder `ContactForm.vue` uses for its one row.
  const payloads = rows.map(buildContactPayload)
  const res = await contact.create(payloads)
  if (!res.isSuccess) {
    // useApi already toasted a summary; this puts the detail on the row (or
    // rows) it actually belongs to, and keeps the draft + modal open.
    applyServerErrors(res.errors, res.error)
    return
  }
  const created = res.data
  toast.success(
    created.length > 1 ? 'Contacts created' : 'Contact created',
    created.length > 1 ? `${created.length} contacts added` : created[0]!.name,
  )
  emit('created', created)
  visible.value = false
}
</script>

<template>
  <UModal
    v-model:open="visible"
    title="New contact"
    v-bind="sheet"
    class="sm:max-w-[42rem]"
    :content="keepOpenOnOutsideClick"
    @enter="onShow"
  >
    <template #body>
      <form ref="rowsEl" class="space-y-6" @submit.prevent="onSubmit">
        <!-- Link banner — the one thing that differs from the page form. When a
             partner is supplied every row is born linked and the link is shown,
             not chosen. -->
        <div
          v-if="locked"
          class="flex items-center gap-2 border border-primary-200 bg-primary-50 px-3 py-2.5 text-[13px] dark:border-primary-900/50 dark:bg-primary-950/30"
        >
          <UIcon name="i-lucide-lock" class="text-xs text-primary-500 dark:text-primary-400" />
          <span class="text-surface-500 dark:text-surface-400">Linking to</span>
          <UIcon name="i-lucide-building-2" class="text-xs text-surface-400" />
          <span class="font-semibold text-surface-800 dark:text-surface-200">{{ partnerName || 'this partner' }}</span>
        </div>

        <!-- A refusal that names no specific row (an unindexed server error, or
             one with no field dictionary at all) — see `applyServerErrors`. -->
        <div
          v-if="formError"
          data-testid="form-error"
          class="border border-rose-200 bg-rose-50 px-3 py-2.5 text-[13px] text-rose-600 dark:border-rose-900/50 dark:bg-rose-950/30"
        >
          {{ formError }}
        </div>

        <!-- One card per contact. Four fields, nothing else — see the doc
             comment above for why the rest was removed rather than collapsed. -->
        <div
          v-for="(row, i) in rows"
          :key="i"
          data-testid="contact-row"
          class="relative border border-surface-200 p-4 dark:border-surface-700"
        >
          <div class="mb-3 flex items-center justify-between">
            <h3 class="text-2xs font-semibold uppercase tracking-widest text-surface-400">
              Contact {{ i + 1 }}
            </h3>
            <UButton
              v-if="rows.length > 1"
              data-testid="remove-row"
              color="neutral"
              variant="ghost"
              icon="i-lucide-x"
              :aria-label="`Remove contact ${i + 1}`"
              class="!h-7 !w-7"
              @click="removeRow(i)"
            />
          </div>
          <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div class="flex flex-col gap-1">
              <label :for="`contact-${i}-name`" class="text-xs font-semibold text-surface-700 dark:text-surface-300">Name *</label>
              <UInput :id="`contact-${i}-name`" v-model="row.name" :color="rowErrors[i]?.name ? 'error' : undefined" :highlight="!!rowErrors[i]?.name" placeholder="Amina Al-Rashid" />
              <small v-if="rowErrors[i]?.name" class="text-rose-500">{{ rowErrors[i]!.name }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label :for="`contact-${i}-jobTitle`" class="text-xs font-semibold text-surface-700 dark:text-surface-300">Job title</label>
              <UInput :id="`contact-${i}-jobTitle`" v-model="row.jobTitle" :color="rowErrors[i]?.jobTitle ? 'error' : undefined" :highlight="!!rowErrors[i]?.jobTitle" placeholder="Program Lead" />
              <small v-if="rowErrors[i]?.jobTitle" class="text-rose-500">{{ rowErrors[i]!.jobTitle }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label :for="`contact-${i}-email`" class="text-xs font-semibold text-surface-700 dark:text-surface-300">Email *</label>
              <UInput :id="`contact-${i}-email`" v-model="row.email" :color="rowErrors[i]?.email ? 'error' : undefined" :highlight="!!rowErrors[i]?.email" placeholder="amina@albirr.org" />
              <small v-if="rowErrors[i]?.email" class="text-rose-500">{{ rowErrors[i]!.email }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label :for="`contact-${i}-phone`" class="text-xs font-semibold text-surface-700 dark:text-surface-300">Phone *</label>
              <UInput :id="`contact-${i}-phone`" v-model="row.phone" :color="rowErrors[i]?.phone ? 'error' : undefined" :highlight="!!rowErrors[i]?.phone" placeholder="+905321234567" />
              <small v-if="rowErrors[i]?.phone" class="text-rose-500">{{ rowErrors[i]!.phone }}</small>
            </div>
          </div>
        </div>

        <UButton
          ref="addRowEl"
          data-testid="add-row"
          variant="ghost"
          label="Add another contact"
          icon="i-lucide-plus"
          class="!px-0"
          :disabled="rows.length >= MAX_ROWS"
          @click="addRow"
        />
      </form>
    </template>
    <template #footer>
      <UButton v-if="!phone" color="neutral" variant="ghost" label="Cancel" @click="visible = false" />
      <UButton
        v-bind="confirm"
        data-testid="create-contacts"
        label="Create Contact"
        icon="i-lucide-check"
        :loading="contact.loading"
        @click="onSubmit"
      />
    </template>
  </UModal>
</template>
