<script setup lang="ts">
/**
 * ContactForm — create (`/contacts/new`) and edit (`/contacts/:id/edit`).
 *
 * Takes PartnerForm's visual language and validation UX (eyebrow sections,
 * `:invalid` + inline messages, scroll-to-first-problem, toast + navigate) but
 * NOT its machinery: a contact has a single write endpoint per mode (POST to
 * create, PUT to update), so there are no collapsible groups, no per-group save,
 * and no dirty tracking — those exist in PartnerForm only because a partner has
 * three write endpoints.
 *
 * `edit` prefills from `initial` and saves a FULL REPLACE via PUT; `create` is
 * the default. The field layout is shared — only seed, channel options, submit,
 * button label, and cancel branch.
 *
 * `ContactCreateModal.vue` shares this file's write model (`FormState`,
 * `blankForm`, `validateContactForm`, `buildContactPayload`) via
 * `contact-form.ts`, rather than duplicating it — the two forms genuinely agree
 * on what is required and what gets sent. What differs is presentation only:
 * the modal is a REPEATER (several rows, four fields each, no navigation on
 * success) built for adding a partner's people quickly; this page form is the
 * single-contact, every-field path a repeater row was never meant to replace.
 */
import { useContactStore } from '~~/layers/contacts/stores/useContactStore'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import {
  type Errors,
  type FormState,
  blankForm,
  buildContactPayload,
  formStateFrom,
  validateContactForm,
} from '~~/layers/contacts/constants/contact-form'
import type { ContactDetail } from '~~/layers/contacts/types/contact'

const props = withDefaults(defineProps<{ mode?: 'create' | 'edit', initial?: ContactDetail }>(), {
  mode: 'create',
  initial: undefined,
})

/**
 * Options that keep whatever this record already holds.
 *
 * The directory offers ACTIVE rows only, so a value retired since this record
 * was written would be absent, the select would show its bare id in place of a
 * name, and the field would read as broken while the form state still held the
 * value. Saving untouched preserves it; picking another option replaces it.
 *
 * Create mode passes nothing and therefore gets the plain directory.
 */
const countryOptions = computed(() => cat.optionsWith('country', props.initial?.country))

const contact = useContactStore()
const cat = useCataloguesStore()
const toast = useAppToast()

const isEdit = computed(() => props.mode === 'edit')
// Edit cancels back to the contact's detail; create back to the list.
const cancelTo = computed(() =>
  isEdit.value && props.initial ? `/contacts/${props.initial.id}` : '/contacts',
)

onMounted(() =>
  cat.ensureLoaded(['contactType', 'contactChannel', 'country', 'language', 'tag']),
)

const form = reactive<FormState>(blankForm())

// Prefill in edit mode. Runs synchronously at setup — the page passes `initial`
// only once the contact is loaded. Mapping lives in `formStateFrom` (shared
// with the payload builder's module) so this file no longer owns the
// read-model-to-form-values translation.
if (props.mode === 'edit' && props.initial) {
  Object.assign(form, formStateFrom(props.initial))
}

// Seed the partner picker's display from the linked partner — the read model
// embeds { id, name }, so the real name shows with no extra fetch.
const partnerInitial = computed(() =>
  (isEdit.value && props.initial?.partner) ? props.initial.partner : null,
)

// Preferred channel: Email/Phone always; WhatsApp only in edit AND only when a
// WhatsApp number is present (the server rule "selectable once a number exists").
const channelOptions = computed(() =>
  cat.options('contactChannel').filter((c) => {
    if (c.id === 'Email' || c.id === 'Phone') return true
    if (c.id === 'WhatsApp') return isEdit.value && !!form.whatsapp.trim()
    return false
  }),
)

// If WhatsApp was the choice and its number is cleared, the option disappears —
// reset the selection so a channel the server would reject can't be submitted.
watch(() => form.whatsapp, () => {
  if (form.preferredChannel === 'WhatsApp' && !form.whatsapp.trim()) form.preferredChannel = null
})

const errors = ref<Errors>({})
const submitted = ref(false)

// Rules themselves live in `validateContactForm` (contact-form.ts) so they are
// testable without mounting this component. This wrapper only adopts the
// result into the component's own `errors` ref for the template to read.
function validate(): boolean {
  const e = validateContactForm(form)
  errors.value = e
  return Object.keys(e).length === 0
}

// After the first attempt, keep validation live as the user edits.
watch(form, () => { if (submitted.value) validate() }, { deep: true })

function scrollToFirstProblem() {
  document.querySelector('.app-invalid')?.scrollIntoView({ behavior: 'smooth', block: 'center' })
}

async function onSubmit() {
  submitted.value = true
  if (!validate()) {
    await nextTick()
    scrollToFirstProblem()
    return
  }
  // Payload shape comes from `buildContactPayload` (contact-form.ts) — see that
  // module's own doc comment for the create/update intersection-type note.
  if (isEdit.value && props.initial) {
    // Edit is a FULL REPLACE (PUT); it returns the full contact, on success
    // navigate to the (fresh) detail page.
    const res = await contact.update(props.initial.id, buildContactPayload(form))
    if (!res.isSuccess) return // useApi already toasted the server's reason
    toast.success('Contact updated', res.data.name)
    navigateTo(`/contacts/${res.data.id}`)
    return
  }
  // Create is a POST returning the batch envelope's list — one entry, since
  // this form submits a single contact. `res.data[0]` is that contact. The
  // store's `create` always takes a list; this form just sends one.
  const res = await contact.create([buildContactPayload(form)])
  if (!res.isSuccess) return // useApi already toasted the server's reason
  const created = res.data[0]!
  toast.success('Contact created', created.name)
  navigateTo(`/contacts/${created.id}`)
}
</script>

<template>
  <form class="space-y-5" @submit.prevent="onSubmit">
    <AppCard>
      <div class="space-y-6">
        <!-- Identity -->
        <section>
          <h3 class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-user" class="text-sm text-primary-500 dark:text-primary-400" />
            Identity
          </h3>
          <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Name *</label>
              <UInput v-model="form.name" :color="errors.name ? 'error' : undefined" :highlight="!!errors.name" placeholder="Amina Al-Rashid" />
              <small v-if="errors.name" class="text-rose-500">{{ errors.name }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Job title</label>
              <UInput v-model="form.jobTitle" placeholder="Program Lead" />
            </div>
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Contact type</label>
              <USelectMenu
                v-model="form.contactType"
                :items="cat.options('contactType')"
                label-key="name"
                value-key="id"
                placeholder="Select type"
                :color="!!errors.contactType ? 'error' : undefined"
                :highlight="!!errors.contactType"
                clear
                :search-input="false"
              />
              <small v-if="errors.contactType" class="text-rose-500">{{ errors.contactType }}</small>
            </div>
          </div>
        </section>

        <!-- Contact -->
        <section>
          <h3 class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-phone" class="text-sm text-primary-500 dark:text-primary-400" />
            Contact
          </h3>
          <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Email *</label>
              <UInput v-model="form.email" :color="errors.email ? 'error' : undefined" :highlight="!!errors.email" placeholder="amina@albirr.org" />
              <small v-if="errors.email" class="text-rose-500">{{ errors.email }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Phone *</label>
              <UInput v-model="form.phone" :color="errors.phone ? 'error' : undefined" :highlight="!!errors.phone" placeholder="+905321234567" />
              <small v-if="errors.phone" class="text-rose-500">{{ errors.phone }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">WhatsApp</label>
              <UInput v-model="form.whatsapp" :color="errors.whatsapp ? 'error' : undefined" :highlight="!!errors.whatsapp" placeholder="+905331112233" />
              <small v-if="errors.whatsapp" class="text-rose-500">{{ errors.whatsapp }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Emergency contact</label>
              <UInput v-model="form.emergencyContact" placeholder="+962791234567" />
            </div>
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Preferred channel</label>
              <USelectMenu
                v-model="form.preferredChannel"
                :items="channelOptions"
                label-key="name"
                value-key="id"
                placeholder="Email or Phone"
                :color="!!errors.preferredChannel ? 'error' : undefined"
                :highlight="!!errors.preferredChannel"
                clear
                :search-input="false"
              />
              <small v-if="errors.preferredChannel" class="text-rose-500">{{ errors.preferredChannel }}</small>
            </div>
            <!-- Additional emails/phones side by side — a nested grid spanning the
                 full width keeps the pair together on one row. -->
            <div class="grid grid-cols-1 gap-4 md:col-span-2 md:grid-cols-2">
              <div class="flex flex-col gap-1">
                <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">
                  Additional emails <span class="font-normal text-surface-400">(Enter or comma)</span>
                </label>
                <UInputTags
                  v-model="form.additionalEmails"
                  :color="errors.additionalEmails ? 'error' : undefined"
                  :highlight="!!errors.additionalEmails"
                  placeholder="mariana.work@example.org"
                  class="w-full"
                />
                <small v-if="errors.additionalEmails" class="text-rose-500">{{ errors.additionalEmails }}</small>
              </div>
              <div class="flex flex-col gap-1">
                <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">
                  Additional phones <span class="font-normal text-surface-400">(Enter or comma)</span>
                </label>
                <UInputTags
                  v-model="form.additionalPhones"
                  :color="errors.additionalPhones ? 'error' : undefined"
                  :highlight="!!errors.additionalPhones"
                  placeholder="+962795550123"
                  class="w-full"
                />
                <small v-if="errors.additionalPhones" class="text-rose-500">{{ errors.additionalPhones }}</small>
              </div>
            </div>
          </div>
        </section>

        <!-- Location -->
        <section>
          <h3 class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-map-pin" class="text-sm text-primary-500 dark:text-primary-400" />
            Location
          </h3>
          <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
            <!-- COUNTRY FIRST, and the order is the contract's rather than a
                 layout choice: the city control lists that country's cities, so
                 it cannot be answered before the country is. -->
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Country</label>
              <CatalogueQuickAdd catalogue="country" @created="rows => form.country = rows[0]!.id">
                <USelectMenu
                  v-model="form.country"
                  :items="countryOptions"
                  :filter-fields="['name', 'code']"
                  label-key="name"
                  value-key="id"
                  placeholder="Select country"
                  :color="!!errors.country ? 'error' : undefined"
                  :highlight="!!errors.country"
                  clear
                >
                  <template #empty="{ searchTerm }">
                    <CatalogueQuickAddEmpty :search="searchTerm" />
                  </template>
                </USelectMenu>
              </CatalogueQuickAdd>
              <small v-if="errors.country" class="text-rose-500">{{ errors.country }}</small>
            </div>
            <CityPicker
              v-model:city-id="form.cityId"
              :country-id="form.country"
              :initial="props.initial?.city ?? null"
              :invalid="!!errors.cityId"
            />
          </div>
        </section>

        <!-- Operations -->
        <section>
          <h3 class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-globe" class="text-sm text-primary-500 dark:text-primary-400" />
            Operations
          </h3>
          <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div class="flex flex-col gap-1">
              <CatalogueSelect
                v-model="form.languages"
                catalogue="language"
                noun="language"
                multiple
                label="Languages"
                :initial="props.initial?.languages"
                placeholder="Select languages"
                :invalid="!!errors.languages"
              />
              <small v-if="errors.languages" class="text-rose-500">{{ errors.languages }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <CatalogueSelect
                v-model="form.tags"
                catalogue="tag"
                noun="tag"
                multiple
                label="Tags"
                :initial="props.initial?.tags"
                placeholder="No tags"
              />
            </div>
          </div>
        </section>

        <!-- Link -->
        <section>
          <h3 class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-building-2" class="text-sm text-primary-500 dark:text-primary-400" />
            Link
          </h3>
          <div class="md:w-1/2">
            <ContactPartnerPicker v-model:partner-id="form.partnerId" :initial="partnerInitial" />
          </div>
        </section>
      </div>
    </AppCard>

    <div class="flex items-center justify-end gap-3">
      <UButton color="neutral" variant="ghost" :label="isEdit ? 'Back to contact' : 'Cancel'" @click="navigateTo(cancelTo)" />
      <UButton
        type="submit"
        :label="isEdit ? 'Save changes' : 'Create contact'"
        icon="i-lucide-check"
        :loading="contact.loading"
      />
    </div>
  </form>
</template>
