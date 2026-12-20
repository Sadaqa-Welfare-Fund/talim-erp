<script setup lang="ts">
/**
 * ContactStatusActions — the status toggle in the contact detail action row.
 *
 * Activeness is a boolean, so exactly one action exists at any moment — a
 * toggle or selector would both misrepresent it and fire on a stray click. One
 * button, whose label and severity follow `isActive`. Modelled on
 * PartnerApprovalActions, minus the popover: there is no reason field, the body
 * is just `{ isActive }`.
 *
 * Deactivating drops the contact from active rosters, so it asks first;
 * activating is benign and applies directly.
 */
import type { ContactDetail } from '~~/layers/contacts/types/contact'
import { useContactStore } from '~~/layers/contacts/stores/useContactStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { toButtonColor } from '~~/layers/shared/utils/button-color'

const props = defineProps<{ contact: ContactDetail }>()

const { hasPermission } = useMyAccess()
const confirm = useAppConfirm()
const toast = useAppToast()
const store = useContactStore()

const canManage = computed(() => hasPermission(srmPerm('contacts', 'manage')))

/** The one action available, derived from the value rather than a rule table. */
const action = computed(() =>
  props.contact.isActive
    ? { isActive: false, label: 'Deactivate', icon: 'i-lucide-ban', severity: 'danger' as const, success: 'Contact deactivated', confirm: true }
    : { isActive: true, label: 'Activate', icon: 'i-lucide-circle-check', severity: 'secondary' as const, success: 'Contact activated', confirm: false },
)

const pending = ref(false)

/** Deactivate asks first; activate applies straight away. */
function start() {
  if (!action.value.confirm) {
    void apply()
    return
  }
  confirm.require({
    header: `Deactivate ${props.contact.name}?`,
    message: 'The contact will be hidden from active rosters. You can reactivate them later.',
    acceptLabel: 'Deactivate',
    rejectLabel: 'Cancel',
    acceptProps: { severity: 'danger' },
    rejectProps: { severity: 'secondary', text: true },
    accept: () => void apply(),
  })
}

async function apply() {
  if (pending.value) return
  const { isActive, success } = action.value
  pending.value = true
  try {
    const res = await store.setActive(props.contact.id, isActive)
    // A failure already toasted the server's reason and left `current` intact,
    // which keeps the button's action correct — nothing more to say here.
    if (res.isSuccess) toast.success(success, props.contact.name)
  }
  finally {
    pending.value = false
  }
}
</script>

<template>
  <UButton
    v-if="canManage"
    :color="toButtonColor(action.severity)"
    variant="outline"
    :label="action.label"
    :icon="action.icon"
    :loading="pending"
    :disabled="pending"
    @click="start"
  />
</template>
