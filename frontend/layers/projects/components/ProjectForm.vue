<script setup lang="ts">
/**
 * ProjectForm — create (`/projects/new`) and edit (`/projects/{id}/edit`).
 *
 * Takes the contact/campaign form language: `AppCard`, eyebrow sections,
 * `:invalid` + inline messages, live re-validation after the first submit,
 * scroll-to-first-problem, toast + navigate. The write shape is FLAT — reference
 * fields carry ids, `priority` the enum NAME.
 *
 * Edit is a FULL-REPLACE PUT of a SMALLER slice: year, project type, campaign,
 * country, currency and exchange rate are immutable and render disabled (campaign
 * as static text). Create sends the full flat shape.
 *
 * The manager is a REQUIRED `UserPicker` in both modes. It used to be dropped from
 * the create shape and carried blind through the edit PUT, on the premise that it
 * was server-owned — the API accepts it, and only `code`/`status` are. Projects
 * predating this carry no manager, so their first edit must supply one.
 *
 * `ProjectCreateModal.vue` is a deliberate DUPLICATE of this file's create path
 * (modal shell, partner-locked, refresh-in-place instead of navigate). Keep the
 * fields and validation in sync across the two.
 */
import type { ProjectDetail } from '~~/layers/projects/types/project'
import {
  buildCreateProjectPayload,
  buildUpdateProjectPayload,
  projectFormStateFrom,
  type ProjectFormState,
} from '~~/layers/projects/constants/project-form'
import { useProjectStore } from '~~/layers/projects/stores/useProjectStore'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'

const props = withDefaults(defineProps<{ mode?: 'create' | 'edit', initial?: ProjectDetail }>(), {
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
const currencyOptions = computed(() => cat.optionsWith('currency', props.initial?.currency))

const project = useProjectStore()
const cat = useCataloguesStore()
const toast = useAppToast()

const isEdit = computed(() => props.mode === 'edit')
const cancelTo = computed(() =>
  isEdit.value && props.initial ? `/projects/${props.initial.id}` : '/projects',
)

onMounted(() => cat.ensureLoaded(['projectType', 'projectPriority', 'country', 'currency', 'tag']))

// Edit seeds from `initial` (the page passes it once loaded); create starts blank.
const form = reactive<ProjectFormState>(
  projectFormStateFrom(props.mode === 'edit' ? props.initial : undefined),
)

// Seeds for the pickers' display in edit mode (read model embeds { id, name }).
const partnerInitial = computed(() =>
  (isEdit.value && props.initial?.partner) ? props.initial.partner : null,
)
const campaignInitial = computed(() =>
  (isEdit.value && props.initial?.campaign) ? props.initial.campaign : null,
)

// Ongoing ⇒ no end date: clear + disable the control (the payload sends null).
watch(() => form.isOngoing, (ongoing) => { if (ongoing) form.endDate = null })

type Errors = Record<string, string>
const errors = ref<Errors>({})
const submitted = ref(false)

function validate(): boolean {
  const e: Errors = {}
  const req = (v: string) => !!v.trim()

  if (!req(form.title)) e.title = 'Title is required'
  if (!req(form.description)) e.description = 'Description is required'
  if (!form.priority) e.priority = 'Priority is required'

  if (!form.partnerId) e.partnerId = 'Partner is required'

  // Editable in BOTH modes (the PUT accepts it), so this stays outside the
  // create-only block. Projects predating the picker have no manager, so their
  // first edit must supply one — deliberate backfill.
  if (!form.managerUserId) e.managerUserId = 'Manager is required'

  if (!form.startDate) e.startDate = 'Start date is required'
  if (!form.isOngoing) {
    if (!form.endDate) e.endDate = 'End date is required unless the project is ongoing'
    else if (form.startDate && form.endDate < form.startDate)
      e.endDate = 'End date must be on or after the start date'
  }

  // Immutable in edit (not accepted by the PUT), so validate them on create only.
  if (!isEdit.value) {
    if (!form.projectType) e.projectType = 'Project type is required'
    if (form.year == null) e.year = 'Year is required'
    else if (!Number.isInteger(form.year) || form.year < 2000 || form.year > 2100)
      e.year = 'Enter a four-digit year'
    if (!form.campaignId) e.campaignId = 'Campaign is required'
    if (!form.country) e.country = 'Country is required'
    if (!form.currency) e.currency = 'Currency is required'
    if (form.exchangeRateToBase == null || form.exchangeRateToBase <= 0)
      e.exchangeRateToBase = 'Enter a rate greater than 0'
  }

  if (form.targetQty == null || form.targetQty < 0) e.targetQty = 'Enter a value of 0 or more'
  if (form.beneficiaryCount == null || form.beneficiaryCount < 0)
    e.beneficiaryCount = 'Enter a value of 0 or more'

  errors.value = e
  return Object.keys(e).length === 0
}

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
  const res = isEdit.value && props.initial
    ? await project.update(props.initial.id, buildUpdateProjectPayload(form))
    : await project.create(buildCreateProjectPayload(form))
  if (!res.isSuccess) return // useApi already surfaced the server's reason.
  toast.success(isEdit.value ? 'Project updated' : 'Project created', res.data.title)
  navigateTo(`/projects/${res.data.id}`)
}
</script>

<template>
  <form class="space-y-5" @submit.prevent="onSubmit">
    <AppCard>
      <div class="space-y-6">
        <!-- Overview -->
        <section>
          <h3 class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-folder" class="text-sm text-primary-500 dark:text-primary-400" />
            Overview
          </h3>
          <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div class="flex flex-col gap-1 md:col-span-2">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Title *</label>
              <UInput v-model="form.title" :color="errors.title ? 'error' : undefined" :highlight="!!errors.title" placeholder="Gaziantep Community Water Resilience" />
              <small v-if="errors.title" class="text-rose-500">{{ errors.title }}</small>
            </div>
            <div class="flex flex-col gap-1 md:col-span-2">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Description *</label>
              <UTextarea v-model="form.description" :rows="3" autoresize :color="errors.description ? 'error' : undefined" :highlight="!!errors.description" placeholder="What this project delivers…" />
              <small v-if="errors.description" class="text-rose-500">{{ errors.description }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <!-- No clear button while the field is locked, as on PrimeVue's Select;
                   Nuxt UI would still offer one and clear the locked value. -->
              <CatalogueSelect
                v-model="form.projectType"
                catalogue="projectType"
                noun="project type"
                label="Project type"
                required
                :initial="props.initial?.projectType"
                placeholder="Select type"
                :invalid="!!errors.projectType"
                :disabled="isEdit"
                :clear="!isEdit"
              />
              <small v-if="errors.projectType" class="text-rose-500">{{ errors.projectType }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Priority *</label>
              <USelectMenu
                v-model="form.priority"
                :items="cat.options('projectPriority')"
                label-key="name"
                value-key="id"
                placeholder="Select priority"
                :color="!!errors.priority ? 'error' : undefined"
                :highlight="!!errors.priority"
                clear
                :search-input="false"
              />
              <small v-if="errors.priority" class="text-rose-500">{{ errors.priority }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Year *</label>
              <!-- An emptied UInputNumber emits `undefined`; `?? null` keeps FormState's
                   `number | null`, as PrimeVue's InputNumber emitted. -->
              <UInputNumber
                :model-value="form.year"
                :color="!!errors.year ? 'error' : undefined"
                :highlight="!!errors.year"
                :format-options="{ useGrouping: false }"
                :min="2000"
                :max="2100"
                :disabled="isEdit"
                placeholder="2027"
                :increment="false"
                :decrement="false"
                @update:model-value="form.year = $event ?? null"
              />
              <small v-if="errors.year" class="text-rose-500">{{ errors.year }}</small>
            </div>
            <div class="flex flex-col gap-1 md:col-span-2">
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

        <!-- Scope -->
        <section>
          <h3 class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-network" class="text-sm text-primary-500 dark:text-primary-400" />
            Scope
          </h3>
          <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div class="flex flex-col gap-1">
              <ContactPartnerPicker v-model:partner-id="form.partnerId" :initial="partnerInitial" required assignable-only />
              <small v-if="errors.partnerId" class="text-rose-500">{{ errors.partnerId }}</small>
            </div>
            <!-- Campaign is immutable via PUT: a read-only display in edit, the
                 server-search picker on create. -->
            <div v-if="isEdit" class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Campaign</label>
              <div class="flex h-[38px] items-center border border-surface-200 bg-surface-50 px-3 text-[13px] text-surface-600 dark:border-surface-700 dark:bg-surface-800 dark:text-surface-400">
                {{ initial?.campaign?.name ?? '—' }}
              </div>
            </div>
            <div v-else class="flex flex-col gap-1">
              <ProjectCampaignPicker v-model:campaign-id="form.campaignId" :initial="campaignInitial" />
              <small v-if="errors.campaignId" class="text-rose-500">{{ errors.campaignId }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Country *</label>
              <!-- No clear button while the field is locked, as on PrimeVue's Select;
                   Nuxt UI would still offer one and clear the locked value. -->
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
                  :disabled="isEdit"
                  :clear="!isEdit"
                >
                  <template #empty="{ searchTerm }">
                    <CatalogueQuickAddEmpty :search="searchTerm" />
                  </template>
                </USelectMenu>
              </CatalogueQuickAdd>
              <small v-if="errors.country" class="text-rose-500">{{ errors.country }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <CityPicker
                v-model:city-id="form.cityId"
                :country-id="form.country"
                :initial="props.initial?.city ?? null"
              />
            </div>
            <!-- Manager — editable in both modes (the PUT accepts it). Sits with
                 the other relational pickers rather than off in Overview. -->
            <div class="flex flex-col gap-1">
              <UserPicker
                v-model:user-id="form.managerUserId"
                :initial="initial?.manager ?? null"
                :invalid="!!errors.managerUserId"
                label="Manager"
                required
              />
              <small v-if="errors.managerUserId" class="text-rose-500">{{ errors.managerUserId }}</small>
            </div>
          </div>
        </section>

        <!-- Timeline -->
        <section>
          <h3 class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-calendar" class="text-sm text-primary-500 dark:text-primary-400" />
            Timeline
          </h3>
          <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Start date *</label>
              <AppDatePicker
                v-model="form.startDate"
                :invalid="!!errors.startDate"
                placeholder="Select start date"
              />
              <small v-if="errors.startDate" class="text-rose-500">{{ errors.startDate }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">
                End date <span v-if="!form.isOngoing">*</span>
              </label>
              <AppDatePicker
                v-model="form.endDate"
                :invalid="!!errors.endDate"
                :disabled="form.isOngoing"
                :placeholder="form.isOngoing ? 'Ongoing, no end date' : 'Select end date'"
              />
              <small v-if="errors.endDate" class="text-rose-500">{{ errors.endDate }}</small>
            </div>
            <div class="flex items-center gap-2">
              <USwitch id="ongoing" v-model="form.isOngoing" />
              <label for="ongoing" class="text-xs font-semibold text-surface-700 dark:text-surface-300">
                Ongoing (no fixed end date)
              </label>
            </div>
          </div>
        </section>

        <!-- Financials -->
        <section>
          <h3 class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-dollar-sign" class="text-sm text-primary-500 dark:text-primary-400" />
            Financials
          </h3>
          <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Currency *</label>
              <!-- No clear button while the field is locked, as on PrimeVue's Select;
                   Nuxt UI would still offer one and clear the locked value. -->
              <CatalogueQuickAdd catalogue="currency" @created="rows => form.currency = rows[0]!.id">
                <USelectMenu
                  v-model="form.currency"
                  :items="currencyOptions"
                  :filter-fields="['name', 'code']"
                  label-key="name"
                  value-key="id"
                  placeholder="Select currency"
                  :color="!!errors.currency ? 'error' : undefined"
                  :highlight="!!errors.currency"
                  :disabled="isEdit"
                  :clear="!isEdit"
                >
                  <template #empty="{ searchTerm }">
                    <CatalogueQuickAddEmpty :search="searchTerm" />
                  </template>
                </USelectMenu>
              </CatalogueQuickAdd>
              <small v-if="errors.currency" class="text-rose-500">{{ errors.currency }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Exchange rate to base *</label>
              <UInputNumber
                :model-value="form.exchangeRateToBase"
                :color="!!errors.exchangeRateToBase ? 'error' : undefined"
                :highlight="!!errors.exchangeRateToBase"
                :format-options="{ minimumFractionDigits: 1, maximumFractionDigits: 6 }"
                :min="0"
                :disabled="isEdit"
                placeholder="1.0"
                :increment="false"
                :decrement="false"
                @update:model-value="form.exchangeRateToBase = $event ?? null"
              />
              <small v-if="errors.exchangeRateToBase" class="text-rose-500">{{ errors.exchangeRateToBase }}</small>
            </div>
          </div>
        </section>

        <!-- Targets -->
        <section>
          <h3 class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-target" class="text-sm text-primary-500 dark:text-primary-400" />
            Targets
          </h3>
          <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Target quantity *</label>
              <UInputNumber
                :model-value="form.targetQty"
                :color="!!errors.targetQty ? 'error' : undefined"
                :highlight="!!errors.targetQty"
                :min="0"
                placeholder="5800"
                :increment="false"
                :decrement="false"
                @update:model-value="form.targetQty = $event ?? null"
              />
              <small v-if="errors.targetQty" class="text-rose-500">{{ errors.targetQty }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Beneficiary count *</label>
              <UInputNumber
                :model-value="form.beneficiaryCount"
                :color="!!errors.beneficiaryCount ? 'error' : undefined"
                :highlight="!!errors.beneficiaryCount"
                :min="0"
                placeholder="24000"
                :increment="false"
                :decrement="false"
                @update:model-value="form.beneficiaryCount = $event ?? null"
              />
              <small v-if="errors.beneficiaryCount" class="text-rose-500">{{ errors.beneficiaryCount }}</small>
            </div>
          </div>
        </section>
      </div>
    </AppCard>

    <div class="flex items-center justify-end gap-3">
      <UButton color="neutral" variant="ghost" :label="isEdit ? 'Back to project' : 'Cancel'" @click="navigateTo(cancelTo)" />
      <UButton
        type="submit"
        :label="isEdit ? 'Save changes' : 'Create project'"
        icon="i-lucide-check"
        :loading="project.loading"
      />
    </div>
  </form>
</template>
