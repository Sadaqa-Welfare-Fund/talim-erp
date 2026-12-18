<script setup lang="ts">
/**
 * CampaignForm — create (`/campaigns/new`) and edit (`/campaigns/:id/edit`).
 *
 * Create and edit share name / type / dates / description / manager. Create
 * additionally offers an INITIAL STATUS (Draft or Active — status is settable only
 * at birth; edit changes it through the status endpoint). Edit prefills from
 * `initial` and omits status.
 *
 * The manager is picked from the Identity directory (`UserPicker`) in BOTH modes
 * and is REQUIRED here, though the API accepts null. It used to be sent as a
 * hardcoded null on create and carried blindly through on edit, because no users
 * endpoint existed to pick from — one does now. Campaigns predating this change
 * carry no manager, so their first edit must supply one.
 */
import { useCampaignStore } from '~~/layers/campaigns/stores/useCampaignStore'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import type { CampaignDetail } from '~~/layers/campaigns/types/campaign'
import {
  buildCreateCampaignPayload,
  buildUpdateCampaignPayload,
  campaignFormStateFrom,
  type CampaignFormState,
} from '~~/layers/campaigns/constants/campaign-form'

const props = withDefaults(defineProps<{ mode?: 'create' | 'edit', initial?: CampaignDetail }>(), {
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
const campaignTypeOptions = computed(() => cat.optionsWith('campaignType', props.initial?.campaignType))

const campaign = useCampaignStore()
const cat = useCataloguesStore()
const toast = useAppToast()

const isEdit = computed(() => props.mode === 'edit')
const cancelTo = computed(() =>
  isEdit.value && props.initial ? `/campaigns/${props.initial.id}` : '/campaigns',
)

onMounted(() => cat.ensureLoaded(['campaignType', 'tag']))

const form = reactive<CampaignFormState>(campaignFormStateFrom(props.initial))

// Birth-only status choice (create). Ids are the enum names the API accepts.
const statusOptions = [
  { id: 'Draft', name: 'Draft' },
  { id: 'Active', name: 'Active' },
]

type Errors = Record<string, string>
const errors = ref<Errors>({})
const submitted = ref(false)

function validate(): boolean {
  const e: Errors = {}
  if (!form.name.trim()) e.name = 'Name is required'
  if (!form.campaignTypeId) e.campaignTypeId = 'Type is required'
  if (!form.startDate) e.startDate = 'Start date is required'
  if (!form.endDate) e.endDate = 'End date is required'
  // Required on the form, though the API accepts null: every campaign gets an
  // accountable owner. Pre-existing campaigns have no manager, so their first
  // edit must supply one — that backfill is deliberate.
  if (!form.managerUserId) e.managerUserId = 'Manager is required'
  if (form.startDate && form.endDate && form.endDate < form.startDate)
    e.endDate = 'End date must be on or after the start date'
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
    ? await campaign.update(props.initial.id, buildUpdateCampaignPayload(form))
    : await campaign.create(buildCreateCampaignPayload(form))
  if (!res.isSuccess) return // useApi already toasted the server's reason
  toast.success(isEdit.value ? 'Campaign updated' : 'Campaign created', res.data.name)
  navigateTo(`/campaigns/${res.data.id}`)
}
</script>

<template>
  <form class="space-y-5" @submit.prevent="onSubmit">
    <AppCard>
      <div class="grid grid-cols-1 gap-4 md:grid-cols-2">
        <div class="flex flex-col gap-1 md:col-span-2">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Name *</label>
          <UInput v-model="form.name" :color="errors.name ? 'error' : undefined" :highlight="!!errors.name" placeholder="Ramadan Appeal 2027" />
          <small v-if="errors.name" class="text-rose-500">{{ errors.name }}</small>
        </div>

        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Type *</label>
          <CatalogueQuickAdd catalogue="campaignType" @created="rows => form.campaignTypeId = rows[0]!.id">
            <USelectMenu
              v-model="form.campaignTypeId"
              :items="campaignTypeOptions"
              label-key="name"
              value-key="id"
              placeholder="Select type"
              :color="!!errors.campaignTypeId ? 'error' : undefined"
              :highlight="!!errors.campaignTypeId"
              clear
            >
              <template #empty="{ searchTerm }">
                <CatalogueQuickAddEmpty :search="searchTerm" />
              </template>
            </USelectMenu>
          </CatalogueQuickAdd>
          <small v-if="errors.campaignTypeId" class="text-rose-500">{{ errors.campaignTypeId }}</small>
        </div>

        <!-- Initial status — create only; status is settable at birth, then only
             through the status endpoint. -->
        <div v-if="!isEdit" class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Initial status</label>
          <USelect
            v-model="form.status"
            :items="statusOptions"
            label-key="name"
            value-key="id"
          />
        </div>
        <div v-else class="hidden md:block" />

        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Start date *</label>
          <AppDatePicker v-model="form.startDate" :invalid="!!errors.startDate" class="w-full" />
          <small v-if="errors.startDate" class="text-rose-500">{{ errors.startDate }}</small>
        </div>
        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">End date *</label>
          <AppDatePicker v-model="form.endDate" :invalid="!!errors.endDate" class="w-full" />
          <small v-if="errors.endDate" class="text-rose-500">{{ errors.endDate }}</small>
        </div>

        <!-- Manager — both modes, required. In edit the picker shows the loaded
             campaign's embedded manager name; in create it starts empty. -->
        <div class="flex flex-col gap-1 md:col-span-2">
          <UserPicker
            v-model:user-id="form.managerUserId"
            :initial="props.initial?.manager ?? null"
            :invalid="!!errors.managerUserId"
            label="Manager"
            required
          />
          <small v-if="errors.managerUserId" class="text-rose-500">{{ errors.managerUserId }}</small>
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

        <div class="flex flex-col gap-1 md:col-span-2">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Description</label>
          <UTextarea v-model="form.description" :rows="3" autoresize placeholder="What this campaign is for…" />
        </div>
      </div>
    </AppCard>

    <div class="flex items-center justify-end gap-3">
      <UButton color="neutral" variant="ghost" :label="isEdit ? 'Back to campaign' : 'Cancel'" @click="navigateTo(cancelTo)" />
      <UButton type="submit" :label="isEdit ? 'Save changes' : 'Create campaign'" icon="i-lucide-check" :loading="campaign.loading" />
    </div>
  </form>
</template>
