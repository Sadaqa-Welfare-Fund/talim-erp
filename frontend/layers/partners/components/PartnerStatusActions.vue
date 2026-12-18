<script setup lang="ts">
/**
 * PartnerStatusActions — the "Change Status" button in the partner profile
 * rail, beside the assessment readout.
 *
 * One button for the whole lifecycle, because the backend routes all four
 * transitions through one endpoint: the menu lists only the moves legal from
 * the current status, each labelled with its verb. When nothing is legal — or
 * the user cannot manage partners — the button is not rendered at all, rather
 * than left behind as a dead disabled control.
 *
 * A popup Menu, not a SplitButton: every transition costs the same deliberate
 * two steps, so no stray click can suspend or archive a partner.
 */
import { severityIconClass } from '~~/layers/shared/utils/menu-severity'
import type { PartnerDetail, PartnerStatusCode } from '~~/layers/partners/types/partner'
import { allowedTransitions, transitionLabel, transitionMeta } from '~~/layers/partners/constants/partner-status'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ partner: PartnerDetail }>()

const { hasPermission } = useMyAccess()
const confirm = useAppConfirm()
const toast = useAppToast()
const store = usePartnerStore()

const from = computed(() => props.partner.status.id as PartnerStatusCode)

const transitions = computed(() =>
  allowedTransitions(from.value).map((to) => ({
    to,
    label: transitionLabel(from.value, to),
    meta: transitionMeta(from.value, to),
  })),
)

const canManage = computed(() => hasPermission(srmPerm('partners', 'manage')))
const interactive = computed(() => canManage.value && transitions.value.length > 0)

// Local, so a background `fetchOne` elsewhere cannot make the button look busy.
const pending = ref(false)

const items = computed(() =>
  transitions.value.map((t) => ({
    label: t.label,
    icon: t.meta.icon,
    ui: { itemLeadingIcon: severityIconClass(t.meta.severity) },
    onSelect: () => start(t.to),
  })),
)

/** Confirming transitions ask first; the rest apply straight away. */
function start(to: PartnerStatusCode) {
  const meta = transitionMeta(from.value, to)
  if (!meta.confirm) {
    void apply(to)
    return
  }
  confirm.require({
    header: meta.confirm.header(props.partner.name),
    message: meta.confirm.message,
    acceptLabel: transitionLabel(from.value, to),
    rejectLabel: 'Cancel',
    acceptProps: { severity: meta.severity === 'danger' ? 'danger' : 'warn' },
    rejectProps: { severity: 'secondary', text: true },
    accept: () => void apply(to),
  })
}

async function apply(to: PartnerStatusCode) {
  if (pending.value) return
  const meta = transitionMeta(from.value, to)
  pending.value = true
  try {
    const res = await store.changeStatus(props.partner.id, to)
    // A rejection already toasted the server's reason and resynced the partner,
    // which recomputes the menu — nothing more to say here.
    if (res.isSuccess) toast.success(meta.success, props.partner.name)
  }
  finally {
    pending.value = false
  }
}
</script>

<template>
  <template v-if="interactive">
    <UDropdownMenu :items="items" :content="{ align: 'start' }">
      <UButton
        color="neutral"
        variant="outline"
        :disabled="pending"
        aria-label="Change Status"
      >
        <UIcon :name="pending ? 'i-lucide-loader-circle' : 'i-lucide-refresh-cw'" class="text-xs" :class="{ 'animate-spin': pending }" />
        <span>Change Status</span>
        <UIcon name="i-lucide-chevron-down" class="text-[10px] opacity-60" />
      </UButton>
    </UDropdownMenu>
  </template>
</template>
