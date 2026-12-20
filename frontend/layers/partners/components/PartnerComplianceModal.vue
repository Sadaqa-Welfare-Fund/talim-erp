<script setup lang="ts">
/**
 * PartnerComplianceModal — edits the compliance slice from the Compliance tab,
 * without leaving the record being read.
 *
 * FAR LESS OF A DUPLICATE than the create modals. `TaskCreateModal`,
 * `ProjectCreateModal` and `ContactCreateModal` each restate their page form's
 * `FormState`, validation AND payload builder, and each carries a note asking
 * the next editor to mirror changes by hand. Here the compliance path is
 * already extracted and pure — `formStateFrom` reads the partner into form
 * values, `buildCompliancePayload` writes them back — so the only things
 * restated are the markup and one required-field rule. Change a compliance
 * RULE and it must be mirrored in `PartnerForm.vue`; change the SHAPE and both
 * follow automatically.
 *
 * FULL REPLACE. `PUT /compliance` owns four fields and takes all of them on
 * every save: an omitted `programAreaJudgements` does not mean "leave the
 * judgements alone", it empties them. That is why this modal carries all four
 * even though a user usually opens it to change one, and why it seeds from the
 * whole partner rather than from the card that was clicked.
 *
 * THE PICKERS SOURCE FROM `optionsWith`, NEVER `options`. A red flag or
 * programme area the partner holds may since have been retired from its
 * catalogue. `formStateFrom` still puts the id into the form, so a plain
 * `options()` would not silently drop it on save — it would do something
 * stranger: the value would be invisible and unremovable here, while the card
 * DIRECTLY BEHIND this dialog still displayed it. One surface, two answers
 * about the same partner. `PartnerForm` sources its pickers the same way and
 * for the same reason.
 */
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import type { PartnerDetail } from '~~/layers/partners/types/partner'
import type { FormState } from '~~/layers/partners/constants/partner-form'
import { formStateFrom, buildCompliancePayload } from '~~/layers/partners/constants/partner-form'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'

const props = defineProps<{ partner: PartnerDetail }>()

const visible = defineModel<boolean>('visible', { default: false })

// Full screen on a phone, confirm pinned to the bottom — see usePhoneSheet.
const { phone, sheet, confirm } = usePhoneSheet()

const store = usePartnerStore()
const cat = useCataloguesStore()
const toast = useAppToast()

const form = reactive<FormState>(formStateFrom(props.partner))
const errors = reactive<{ dueDiligenceStatus?: string }>({})

/**
 * What this partner already holds on the programme-area catalogue, handed to all three judgement pickers as their
 * `initial`, carrying the partner's own claim as well: a retired area must survive in whichever of them holds it,
 * and the served areas are on the profile write rather than this one — but they share the catalogue, so the same
 * retired row can reach any of them.
 */
const heldProgramAreas = computed(() => [
  ...props.partner.servedProgramAreas,
  ...props.partner.programAreaJudgements,
])

/**
 * Reseeded on every open, not on mount. A cancelled edit must not survive into
 * the next one, and the partner may have changed underneath — approval, the
 * MoU, or a save from the edit page all replace it while this modal sits closed.
 */
function onShow() {
  Object.assign(form, formStateFrom(props.partner))
  delete errors.dueDiligenceStatus
}

/**
 * The one rule from `PartnerForm.validateCompliance`, restated. Risk level used to
 * be the second: it is derived from the assessment score now, so this surface has
 * nothing to ask about it.
 */
function validate(): boolean {
  delete errors.dueDiligenceStatus
  if (!form.dueDiligenceStatus) errors.dueDiligenceStatus = 'Due diligence status is required'
  return !errors.dueDiligenceStatus
}

async function onSubmit() {
  if (!validate()) return
  const res = await store.updateCompliance(props.partner.id, buildCompliancePayload(form))
  // `useApi` already surfaced the server's reason; the dialog stays open so the
  // user's edits are still there to correct.
  if (!res.isSuccess) return
  visible.value = false
  toast.success('Compliance updated', props.partner.name)
}
</script>

<template>
  <UModal
    v-model:open="visible"
    title="Edit compliance"
    v-bind="sheet"
    class="sm:max-w-[46rem]"
    :content="keepOpenOnOutsideClick"
    @enter="onShow"
  >
    <template #body>
      <form class="grid grid-cols-1 gap-4 md:grid-cols-2" @submit.prevent="onSubmit">
        <div class="flex flex-col gap-1">
          <label
            for="compliance-due-diligence"
            class="text-xs font-semibold text-surface-700 dark:text-surface-300"
          >Due diligence status *</label>
          <USelectMenu
            id="compliance-due-diligence"
            v-model="form.dueDiligenceStatus"
            :items="cat.options('dueDiligenceStatus')"
            label-key="name"
            value-key="id"
            placeholder="Select status"
            :color="!!errors.dueDiligenceStatus ? 'error' : undefined"
            :highlight="!!errors.dueDiligenceStatus"
            clear
            :search-input="false"
          />
          <small v-if="errors.dueDiligenceStatus" class="text-rose-500">
            {{ errors.dueDiligenceStatus }}
          </small>
        </div>

        <CatalogueSelect
          id="compliance-red-flags"
          v-model="form.redFlags"
          catalogue="redFlag"
          noun="red flag"
          multiple
          label="Red flags"
          :initial="props.partner.redFlags"
          placeholder="Select red flags"
          class="md:col-span-2"
        />

        <CatalogueSelect
          id="compliance-recommended"
          v-model="form.recommendedFor"
          catalogue="programArea"
          noun="program area"
          multiple
          label="Recommended for"
          :initial="heldProgramAreas"
          placeholder="Program areas"
        />

        <CatalogueSelect
          id="compliance-caution"
          v-model="form.cautionFor"
          catalogue="programArea"
          noun="program area"
          multiple
          label="Use caution for"
          :initial="heldProgramAreas"
          placeholder="Program areas"
        />

        <CatalogueSelect
          id="compliance-avoid"
          v-model="form.avoidFor"
          catalogue="programArea"
          noun="program area"
          multiple
          label="Avoid for"
          :initial="heldProgramAreas"
          placeholder="Program areas"
        />

        <div class="flex flex-col gap-1 md:col-span-2">
          <label
            for="compliance-recommendation"
            class="text-xs font-semibold text-surface-700 dark:text-surface-300"
          >Recommendation summary</label>
          <UTextarea
            id="compliance-recommendation"
            v-model="form.recommendationSummary"
            :rows="3"
            autoresize
            placeholder="Strengths, track record, suitability…"
          />
        </div>
      </form>
    </template>
    <template #footer>
      <UButton v-if="!phone" color="neutral" variant="ghost" label="Cancel" @click="visible = false" />
      <UButton
        v-bind="confirm"
        label="Save Compliance"
        icon="i-lucide-check"
        :loading="store.saving"
        @click="onSubmit"
      />
    </template>
  </UModal>
</template>
