<script setup lang="ts">
/**
 * PartnerBankAccountsPanel — the partner's bank accounts, and the one place to
 * add another without opening Edit Partner.
 *
 * Adding goes through `usePartnerStore.addBankAccount`, which re-reads the
 * partner and sends its whole profile back with the account appended: there is
 * no bank-account endpoint, only the profile's full replace.
 */
import type { BankAccount, CreatePartnerBankAccount, PartnerDetail } from '~~/layers/partners/types/partner'
import { entity } from '~~/layers/shared/theme/tokens'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import PartnerBankAccountDialog from '~~/layers/partners/components/form/PartnerBankAccountDialog.vue'

const props = withDefaults(defineProps<{
  partner: PartnerDetail
  /** `needsBankAccount(partner)` — the Bank Accounts tab badge answers the same. */
  needsAccount?: boolean
}>(), { needsAccount: false })

const { hasPermission } = useMyAccess()
const toast = useAppToast()
const store = usePartnerStore()

const accounts = computed(() => props.partner.bankAccounts)
const canManage = computed(() => hasPermission(srmPerm('partners', 'manage')))

const dialogOpen = ref(false)
/** What the dialog opens with: null for a blank form, or what was typed before a failed save. */
const draft = ref<CreatePartnerBankAccount | null>(null)
const saving = ref(false)

function openAdd() {
  draft.value = null
  dialogOpen.value = true
}

async function onSave(account: CreatePartnerBankAccount) {
  saving.value = true
  try {
    const res = await store.addBankAccount(props.partner.id, account)
    if (res.isSuccess) {
      toast.success('Bank account added', props.partner.name)
      return
    }
    // The server's reason is already toasted. The dialog closed itself on
    // save, so bring it back holding what was typed rather than lose it.
    draft.value = account
    dialogOpen.value = true
  }
  finally {
    saving.value = false
  }
}

/**
 * The missing-account alert, in the Compliance cards' open-item treatment so the
 * tab's "!" badge points at something that looks like it. It REPLACES the empty
 * state rather than sitting on it — both would say "no accounts" twice. Says
 * why it matters (nowhere to pay) and where the fix lives; a reader without
 * `partners.manage` has no Edit Partner button, so it names who can act.
 */
const missingAccountNote = computed(() => {
  const why = 'This partner is active and approved for new projects, but there is no account to send payments to.'
  return canManage.value
    ? `${why} Add one with Add bank account.`
    : `${why} A partner manager can add one.`
})

interface Field {
  label: string
  key: keyof BankAccount
}

// Rendered in order; falsy values fall back to a dash in the template.
const fields: Field[] = [
  { label: 'Account No', key: 'accountNo' },
  { label: 'Bank Name', key: 'bankName' },
  { label: 'Account Name', key: 'accountName' },
  { label: 'Branch', key: 'branch' },
  { label: 'SWIFT', key: 'swiftCode' },
  { label: 'IBAN', key: 'iban' },
  { label: 'Address', key: 'address' },
]
</script>

<template>
  <div class="space-y-3">
    <div v-if="canManage" class="flex justify-end">
      <UButton
        label="Add bank account"
        icon="i-lucide-plus"
        color="primary"
        class="max-md:w-full max-md:justify-center"
        :loading="saving"
        :disabled="saving"
        @click="openAdd"
      />
    </div>

    <div v-if="accounts.length" class="space-y-3">
      <div
        v-for="(account, i) in accounts"
        :key="i"
        class="border border-surface-200 bg-surface-0 p-5 dark:border-surface-700 dark:bg-surface-800"
      >
        <div class="flex items-start justify-between gap-3">
          <div class="grid flex-1 grid-cols-2 gap-x-8 gap-y-4 md:grid-cols-4">
            <div v-for="f in fields" :key="f.key" class="min-w-0">
              <p class="mb-0.5 text-[10px] uppercase tracking-wide text-surface-400">{{ f.label }}</p>
              <p class="text-[13px] font-semibold text-surface-800 break-all dark:text-surface-200">
                {{ account[f.key] || '—' }}
              </p>
            </div>
            <div>
              <p class="mb-0.5 text-[10px] uppercase tracking-wide text-surface-400">Currency</p>
              <AppStatusChip :accent="entity.partner" :label="account.currency" />
            </div>
          </div>
        </div>
        <div v-if="account.isOfficial" class="mt-3 border-t border-surface-100 pt-3 dark:border-surface-700">
          <AppStatusChip :accent="entity.partner" label="Official account" />
        </div>
      </div>
    </div>

    <AppCard
      v-else-if="props.needsAccount"
      label="Bank accounts"
      icon="i-lucide-landmark"
      padding="sm"
      class="border-t-2 border-t-amber-400 dark:border-t-amber-500"
    >
      <p class="text-sm font-semibold text-amber-700 dark:text-amber-300">No bank account on file</p>
      <div
        data-todo="bank"
        class="mt-3 bg-amber-50 px-3 py-2 text-xs leading-relaxed text-amber-700 dark:bg-amber-950/30 dark:text-amber-300"
      >
        {{ missingAccountNote }}
      </div>
    </AppCard>

    <AppEmptyState
      v-else
      icon="i-lucide-landmark"
      title="No bank accounts"
      subtitle="This partner has no bank accounts on record."
    />

    <PartnerBankAccountDialog v-model:visible="dialogOpen" :account="draft" @save="onSave" />
  </div>
</template>
