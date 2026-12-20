<script setup lang="ts">
/**
 * ProjectCreateModal — create a project from a modal, without leaving the page.
 * A deliberate, self-contained DUPLICATE of `ProjectForm.vue`'s create path
 * (fields, `FormState`, validation, `buildPayload`) — kept separate so the create
 * PAGE stays untouched. If you change a field or rule here, mirror it in
 * `ProjectForm.vue` (and vice versa).
 *
 * SYMMETRIC lock: pass EITHER a partner OR a campaign. The locked side shows a
 * read-only banner and is forced into the payload; the other side is the editable
 * picker and is required. The partner Projects tab locks the partner; the
 * campaign Projects tab locks the campaign — same modal, inverted pre-set value.
 * On success it does NOT navigate (the page form's job): it toasts, emits
 * `created`, and closes; the opener refreshes its own roster.
 */
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import type { CreateProjectPayload, ProjectDetail } from '~~/layers/projects/types/project'
import { useProjectStore } from '~~/layers/projects/stores/useProjectStore'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'

const props = defineProps<{
  partnerId?: string
  partnerName?: string
  campaignId?: string
  campaignName?: string
}>()
const emit = defineEmits<{ created: [project: ProjectDetail] }>()

const visible = defineModel<boolean>('visible', { default: false })

// Full screen on a phone, confirm pinned to the bottom — see usePhoneSheet.
const { phone, sheet, confirm } = usePhoneSheet()

const project = useProjectStore()
const cat = useCataloguesStore()
const toast = useAppToast()

const partnerLocked = computed(() => !!props.partnerId)
const campaignLocked = computed(() => !!props.campaignId)

interface FormState {
  title: string
  description: string
  projectType: string | null
  priority: string | null
  year: number | null
  partnerId: string | undefined
  campaignId: string | undefined
  country: string | null
  cityId: string | null
  managerUserId: string | undefined
  startDate: Date | null
  endDate: Date | null
  isOngoing: boolean
  currency: string | null
  exchangeRateToBase: number | null
  targetQty: number | null
  beneficiaryCount: number | null
}

function blankForm(): FormState {
  return {
    title: '',
    description: '',
    projectType: null,
    priority: null,
    year: null,
    partnerId: props.partnerId,
    campaignId: props.campaignId,
    country: null,
    cityId: null,
    managerUserId: undefined,
    startDate: null,
    endDate: null,
    isOngoing: false,
    currency: null,
    exchangeRateToBase: 1,
    targetQty: null,
    beneficiaryCount: null,
  }
}

const form = reactive<FormState>(blankForm())

watch(() => form.isOngoing, (ongoing) => { if (ongoing) form.endDate = null })

type Errors = Record<string, string>
const errors = ref<Errors>({})
const submitted = ref(false)

function validate(): boolean {
  const e: Errors = {}
  const req = (v: string) => !!v.trim()

  if (!req(form.title)) e.title = 'Title is required'
  if (!req(form.description)) e.description = 'Description is required'
  if (!form.projectType) e.projectType = 'Project type is required'
  if (!form.priority) e.priority = 'Priority is required'

  if (form.year == null) e.year = 'Year is required'
  else if (!Number.isInteger(form.year) || form.year < 2000 || form.year > 2100)
    e.year = 'Enter a four-digit year'

  // The locked side is forced; validate the other, editable side as required.
  if (!partnerLocked.value && !form.partnerId) e.partnerId = 'Partner is required'
  if (!campaignLocked.value && !form.campaignId) e.campaignId = 'Campaign is required'
  if (!form.country) e.country = 'Country is required'

  if (!form.managerUserId) e.managerUserId = 'Manager is required'

  if (!form.startDate) e.startDate = 'Start date is required'
  if (!form.isOngoing) {
    if (!form.endDate) e.endDate = 'End date is required unless the project is ongoing'
    else if (form.startDate && form.endDate < form.startDate)
      e.endDate = 'End date must be on or after the start date'
  }

  if (!form.currency) e.currency = 'Currency is required'
  if (form.exchangeRateToBase == null || form.exchangeRateToBase <= 0)
    e.exchangeRateToBase = 'Enter a rate greater than 0'

  if (form.targetQty == null || form.targetQty < 0) e.targetQty = 'Enter a value of 0 or more'
  if (form.beneficiaryCount == null || form.beneficiaryCount < 0)
    e.beneficiaryCount = 'Enter a value of 0 or more'

  errors.value = e
  return Object.keys(e).length === 0
}

watch(form, () => { if (submitted.value) validate() }, { deep: true })

const titleInput = ref()

function onShow() {
  Object.assign(form, blankForm())
  errors.value = {}
  submitted.value = false
  cat.ensureLoaded(['projectType', 'projectPriority', 'country', 'currency'])
  nextTick(() => titleInput.value?.inputRef?.focus())
}

function scrollToFirstProblem() {
  document.querySelector('.app-invalid')?.scrollIntoView({ behavior: 'smooth', block: 'center' })
}

function buildPayload(): CreateProjectPayload {
  return {
    title: form.title.trim(),
    year: form.year!,
    projectTypeId: form.projectType!,
    campaignId: props.campaignId ?? form.campaignId ?? null,
    partnerId: (props.partnerId ?? form.partnerId)!,
    countryId: form.country!,
    startDate: form.startDate!.toISOString(),
    endDate: form.isOngoing ? null : form.endDate!.toISOString(),
    priority: form.priority!,
    isOngoing: form.isOngoing,
    currencyId: form.currency!,
    exchangeRateToBase: form.exchangeRateToBase!,
    cityId: form.cityId,
    description: form.description.trim(),
    managerUserId: form.managerUserId!,
    targetQty: form.targetQty!,
    beneficiaryCount: form.beneficiaryCount!,
  }
}

async function onSubmit() {
  submitted.value = true
  if (!validate()) {
    await nextTick()
    scrollToFirstProblem()
    return
  }
  const res = await project.create(buildPayload())
  if (!res.isSuccess) return // useApi already surfaced the reason; keep the draft.
  toast.success('Project created', res.data.title)
  emit('created', res.data)
  visible.value = false
}
</script>

<template>
  <UModal
    v-model:open="visible"
    title="New project"
    v-bind="sheet"
    class="sm:max-w-[46rem]"
    :content="keepOpenOnOutsideClick"
    @enter="onShow"
  >
    <template #body>
      <form class="space-y-6" @submit.prevent="onSubmit">
        <!-- The locked side — a partner (partner tab) or a campaign (campaign tab). -->
        <div
          v-if="partnerLocked"
          class="flex items-center gap-2 border border-primary-200 bg-primary-50 px-3 py-2.5 text-[13px] dark:border-primary-900/50 dark:bg-primary-950/30"
        >
          <UIcon name="i-lucide-lock" class="text-xs text-primary-500 dark:text-primary-400" />
          <span class="text-surface-500 dark:text-surface-400">Linking to</span>
          <UIcon name="i-lucide-building-2" class="text-xs text-surface-400" />
          <span class="font-semibold text-surface-800 dark:text-surface-200">{{ partnerName || 'this partner' }}</span>
        </div>
        <div
          v-else-if="campaignLocked"
          class="flex items-center gap-2 border border-primary-200 bg-primary-50 px-3 py-2.5 text-[13px] dark:border-primary-900/50 dark:bg-primary-950/30"
        >
          <UIcon name="i-lucide-lock" class="text-xs text-primary-500 dark:text-primary-400" />
          <span class="text-surface-500 dark:text-surface-400">Part of campaign</span>
          <UIcon name="i-lucide-megaphone" class="text-xs text-surface-400" />
          <span class="font-semibold text-surface-800 dark:text-surface-200">{{ campaignName || 'this campaign' }}</span>
        </div>

        <!-- Overview -->
        <section>
          <h3 class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-folder" class="text-sm text-primary-500 dark:text-primary-400" />
            Overview
          </h3>
          <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div class="flex flex-col gap-1 md:col-span-2">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Title *</label>
              <UInput ref="titleInput" v-model="form.title" :color="errors.title ? 'error' : undefined" :highlight="!!errors.title" placeholder="Gaziantep Community Water Resilience" />
              <small v-if="errors.title" class="text-rose-500">{{ errors.title }}</small>
            </div>
            <div class="flex flex-col gap-1 md:col-span-2">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Description *</label>
              <UTextarea v-model="form.description" :rows="3" autoresize :color="errors.description ? 'error' : undefined" :highlight="!!errors.description" placeholder="What this project delivers…" />
              <small v-if="errors.description" class="text-rose-500">{{ errors.description }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <CatalogueSelect
                v-model="form.projectType"
                catalogue="projectType"
                noun="project type"
                label="Project type"
                required
                placeholder="Select type"
                :invalid="!!errors.projectType"
                clear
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
                placeholder="2027"
                :increment="false"
                :decrement="false"
                @update:model-value="form.year = $event ?? null"
              />
              <small v-if="errors.year" class="text-rose-500">{{ errors.year }}</small>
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
            <!-- Partner picker only in the (unused here) open mode; the banner above
                 stands in for it when locked. -->
            <div v-if="!partnerLocked" class="flex flex-col gap-1">
              <ContactPartnerPicker v-model:partner-id="form.partnerId" required assignable-only />
              <small v-if="errors.partnerId" class="text-rose-500">{{ errors.partnerId }}</small>
            </div>
            <div v-if="!campaignLocked" class="flex flex-col gap-1">
              <ProjectCampaignPicker v-model:campaign-id="form.campaignId" />
              <small v-if="errors.campaignId" class="text-rose-500">{{ errors.campaignId }}</small>
            </div>
            <div class="flex flex-col gap-1">
              <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Country *</label>
              <CatalogueQuickAdd catalogue="country" @created="rows => form.country = rows[0]!.id">
                <USelectMenu
                  v-model="form.country"
                  :items="cat.options('country')"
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
            <div class="flex flex-col gap-1">
              <CityPicker
                v-model:city-id="form.cityId"
                :country-id="form.country"
                :initial="null"
              />
            </div>
            <div class="flex flex-col gap-1">
              <UserPicker
                v-model:user-id="form.managerUserId"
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
              <USwitch id="modal-ongoing" v-model="form.isOngoing" />
              <label for="modal-ongoing" class="text-xs font-semibold text-surface-700 dark:text-surface-300">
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
              <CatalogueQuickAdd catalogue="currency" @created="rows => form.currency = rows[0]!.id">
                <USelectMenu
                  v-model="form.currency"
                  :items="cat.options('currency')"
                  :filter-fields="['name', 'code']"
                  label-key="name"
                  value-key="id"
                  placeholder="Select currency"
                  :color="!!errors.currency ? 'error' : undefined"
                  :highlight="!!errors.currency"
                  clear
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
      </form>
    </template>
    <template #footer>
      <UButton v-if="!phone" color="neutral" variant="ghost" label="Cancel" @click="visible = false" />
      <UButton v-bind="confirm" label="Create Project" icon="i-lucide-check" :loading="project.loading" @click="onSubmit" />
    </template>
  </UModal>
</template>
