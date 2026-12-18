<script setup lang="ts">
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import type { CreatePartnerBankAccount } from '~~/layers/partners/types/partner'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'

// Bank-account currency saves the ISO `code` (e.g. "USD") from the currency
// catalogue — sourced from the aggregated catalogues service, cached/deduped.
const cat = useCataloguesStore()
onMounted(() => cat.ensureLoaded(['currency']))

const props = defineProps<{
  visible: boolean
  /** When editing, the account to seed the form with; null for a new account. */
  account: CreatePartnerBankAccount | null
}>()

const emit = defineEmits<{
  'update:visible': [value: boolean]
  save: [account: CreatePartnerBankAccount]
}>()

// Full screen on a phone, confirm pinned to the bottom — see usePhoneSheet.
const { phone, sheet, confirm } = usePhoneSheet()

function empty(): CreatePartnerBankAccount {
  return {
    accountNo: '',
    accountName: '',
    bankName: '',
    branch: null,
    address: null,
    swiftCode: null,
    iban: null,
    currency: '',
    isOfficial: false,
  }
}

const form = ref<CreatePartnerBankAccount>(empty())
const errors = ref<Record<string, string>>({})

// Reseed the form whenever the dialog opens (new vs edit).
watch(
  () => props.visible,
  (open) => {
    if (open) {
      form.value = props.account ? { ...props.account } : empty()
      errors.value = {}
    }
  },
)

function validate(): boolean {
  const e: Record<string, string> = {}
  if (!form.value.accountNo.trim()) e.accountNo = 'Account number is required'
  if (!form.value.accountName.trim()) e.accountName = 'Account name is required'
  if (!form.value.bankName.trim()) e.bankName = 'Bank name is required'
  if (!form.value.currency) e.currency = 'Currency is required'
  errors.value = e
  return Object.keys(e).length === 0
}

// Optional text fields normalise empty string → null to match the payload shape.
function nullable(v: string | null): string | null {
  return v && v.trim() ? v.trim() : null
}

function onSave() {
  if (!validate()) return
  emit('save', {
    ...form.value,
    branch: nullable(form.value.branch),
    address: nullable(form.value.address),
    swiftCode: nullable(form.value.swiftCode),
    iban: nullable(form.value.iban),
  })
  emit('update:visible', false)
}
</script>

<template>
  <UModal
    :open="visible"
    title="Bank account"
    v-bind="sheet"
    class="sm:max-w-[36rem]"
    :content="keepOpenOnOutsideClick"
    @update:open="emit('update:visible', $event)"
  >
    <template #body>
      <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Account No *</label>
          <UInput v-model="form.accountNo" :color="errors.accountNo ? 'error' : undefined" :highlight="!!errors.accountNo" placeholder="0123456789" />
          <small v-if="errors.accountNo" class="text-rose-500">{{ errors.accountNo }}</small>
        </div>
        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Bank Name *</label>
          <UInput v-model="form.bankName" :color="errors.bankName ? 'error' : undefined" :highlight="!!errors.bankName" placeholder="Kuveyt Türk Katılım Bankası" />
          <small v-if="errors.bankName" class="text-rose-500">{{ errors.bankName }}</small>
        </div>
        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Account Name *</label>
          <UInput v-model="form.accountName" :color="errors.accountName ? 'error' : undefined" :highlight="!!errors.accountName" placeholder="Main Operations" />
          <small v-if="errors.accountName" class="text-rose-500">{{ errors.accountName }}</small>
        </div>
        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Currency *</label>
          <!-- Searchable, like every other catalogue control, and searching the
               CODE as well as the name. Currency is the one catalogue whose code
               is what people know and what gets persisted (`option-value="code"`),
               so a filter over the label alone would answer nothing for someone
               typing "USD" — which is the only way anybody looks a currency up. -->
          <CatalogueQuickAdd catalogue="currency" @created="rows => form.currency = rows[0]!.code ?? ''">
            <USelectMenu
              v-model="form.currency"
              :items="cat.options('currency')"
              label-key="name"
              value-key="code"
              placeholder="Select currency"
              :color="!!errors.currency ? 'error' : undefined"
              :highlight="!!errors.currency"
              :filter-fields="['name', 'code']"
            >
              <template #empty="{ searchTerm }">
                <CatalogueQuickAddEmpty :search="searchTerm" />
              </template>
            </USelectMenu>
          </CatalogueQuickAdd>
          <small v-if="errors.currency" class="text-rose-500">{{ errors.currency }}</small>
        </div>
        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Branch</label>
          <UInput v-model.nullable="form.branch" placeholder="Fatih Branch" />
        </div>
        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">SWIFT</label>
          <UInput v-model.nullable="form.swiftCode" placeholder="KTEFTRIS" />
        </div>
        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">IBAN</label>
          <UInput v-model.nullable="form.iban" placeholder="TR33…" />
        </div>
        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Address</label>
          <UInput v-model.nullable="form.address" placeholder="1 Example St, Sydney NSW 2000" />
        </div>
        <div class="flex items-center gap-2 sm:col-span-2">
          <UCheckbox id="bank-official" v-model="form.isOfficial" />
          <label for="bank-official" class="text-xs font-medium text-surface-700 dark:text-surface-300">
            Official account
          </label>
        </div>
      </div>
    </template>
    <template #footer>
      <UButton v-if="!phone" color="neutral" variant="ghost" label="Cancel" @click="emit('update:visible', false)" />
      <UButton v-bind="confirm" label="Save Account" icon="i-lucide-check" @click="onSave" />
    </template>
  </UModal>
</template>
