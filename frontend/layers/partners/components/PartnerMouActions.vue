<script setup lang="ts">
/**
 * PartnerMouActions — records the partner's memorandum of understanding as
 * signed, from the MoU card in the Compliance tab.
 *
 * ONE ACTION, AND ONLY WHILE UNSIGNED. There is no unsign: once `mouSigned` is
 * true this renders nothing at all, rather than a disabled control implying a
 * toggle that does not exist.
 *
 * IT CONFIRMS AND `PartnerApprovalActions` DOES NOT, and that difference is the
 * point rather than an inconsistency. The two sit side by side in the same
 * band, at the same size, in cards of the same shape — one flips back on a
 * second click, the other cannot be undone from anywhere in this client. If
 * both opened the same anchored popover, the only irreversible act on the page
 * would be indistinguishable from the one that reverses itself. So this joins
 * the family `PartnerStatusActions` established for one-way doors:
 * `confirm.require()`, header naming the partner, the consequence stated.
 *
 * NO FIELDS AT ALL, unlike approval's optional reason. The endpoint declares no
 * request type: it takes no reason and no date, and stamps the server's own
 * clock and the caller's identity. So an MoU signed on paper last month is
 * recorded as signed today — the client cannot say otherwise, and inventing a
 * date field it could not send would be worse than the imprecision.
 *
 * HIDING THIS CONTROL IS THE ONLY LATCH THERE IS. The endpoint runs no state
 * check, so a second call overwrites the recorded date and signer and logs a
 * second signing. `partner.mouSigned` is as fresh as the last response adopted,
 * which is to say stale as soon as somebody else signs while this page is open.
 * Nothing here can close that window — no body means no precondition to send —
 * so it is documented rather than papered over. See `usePartnerStore.signMou`.
 */
import type { PartnerDetail } from '~~/layers/partners/types/partner'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ partner: PartnerDetail }>()

const { hasPermission } = useMyAccess()
const confirm = useAppConfirm()
const toast = useAppToast()
const store = usePartnerStore()

const canManage = computed(() => hasPermission(srmPerm('partners', 'manage')))
/** Derived from the partner itself, never from a local rule table. */
const available = computed(() => canManage.value && !props.partner.mouSigned)

// Local, so a background fetch elsewhere cannot make this button look busy.
const pending = ref(false)

function start() {
  confirm.require({
    header: `Record the MoU for ${props.partner.name}?`,
    message: 'This marks the memorandum as signed and cannot be undone.',
    acceptLabel: 'Mark MoU signed',
    rejectLabel: 'Cancel',
    acceptProps: { severity: 'warn' },
    rejectProps: { severity: 'secondary', text: true },
    accept: () => void apply(),
  })
}

async function apply() {
  if (pending.value) return
  pending.value = true
  try {
    const res = await store.signMou(props.partner.id)
    // A rejection already toasted the server's reason and changed nothing.
    if (res.isSuccess) toast.success('MoU recorded', props.partner.name)
  }
  finally {
    pending.value = false
  }
}
</script>

<template>
  <UButton
    v-if="available"
    color="neutral"
    variant="outline"
    label="Mark MoU Signed"
    icon="i-lucide-file-pen"
    :loading="pending"
    :disabled="pending"
    @click="start"
  />
</template>
