<script setup lang="ts">
/**
 * CampaignStatusActions — the "Change Status" button in the campaign detail
 * action row. Mirrors PartnerStatusActions: campaign status is a lifecycle state
 * machine, so one button opens a Menu listing only the moves legal from the
 * current status. A popup Menu (not a SplitButton) so every transition costs the
 * same deliberate two steps.
 *
 * On a phone (`sheet`) the trigger is the More button and the moves open in a
 * bottom sheet that names the current status and says what each move does —
 * room a dropdown on a narrow screen does not have.
 */
import { severityIconClass } from '~~/layers/shared/utils/menu-severity'
import type { CampaignDetail } from '~~/layers/campaigns/types/campaign'
import {
  allowedTransitions,
  transitionLabel,
  transitionMeta,
  type CampaignStatusCode,
} from '~~/layers/campaigns/constants/campaign-status'
import { useCampaignStore } from '~~/layers/campaigns/stores/useCampaignStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ campaign: CampaignDetail, sheet?: boolean }>()

const { hasPermission } = useMyAccess()
const confirm = useAppConfirm()
const toast = useAppToast()
const store = useCampaignStore()

const from = computed(() => props.campaign.status.id)

const transitions = computed(() =>
  allowedTransitions(from.value).map((to) => ({
    to,
    label: transitionLabel(from.value, to),
    meta: transitionMeta(from.value, to),
  })),
)

const canManage = computed(() => hasPermission(srmPerm('campaigns', 'manage')))
const interactive = computed(() => canManage.value && transitions.value.length > 0)

const pending = ref(false)
const sheetOpen = ref(false)

function choose(to: CampaignStatusCode) {
  sheetOpen.value = false
  start(to)
}

const items = computed(() =>
  transitions.value.map((t) => ({
    label: t.label,
    icon: t.meta.icon,
    ui: { itemLeadingIcon: severityIconClass(t.meta.severity) },
    onSelect: () => start(t.to),
  })),
)

/** Archive confirms first; the rest apply straight away. */
function start(to: CampaignStatusCode) {
  const meta = transitionMeta(from.value, to)
  if (!meta.confirm) {
    void apply(to)
    return
  }
  confirm.require({
    header: meta.confirm.header(props.campaign.name),
    message: meta.confirm.message,
    acceptLabel: transitionLabel(from.value, to),
    rejectLabel: 'Cancel',
    acceptProps: { severity: 'danger' },
    rejectProps: { severity: 'secondary', text: true },
    accept: () => void apply(to),
  })
}

async function apply(to: CampaignStatusCode) {
  if (pending.value) return
  const meta = transitionMeta(from.value, to)
  pending.value = true
  try {
    const res = await store.changeStatus(props.campaign.id, to)
    // A rejection already toasted the server's reason and resynced the campaign,
    // which recomputes the menu — nothing more to say here.
    if (res.isSuccess) toast.success(meta.success, props.campaign.name)
  }
  finally {
    pending.value = false
  }
}
</script>

<template>
  <template v-if="interactive && sheet">
    <UButton
      color="neutral"
      variant="ghost"
      :icon="pending ? 'i-lucide-loader-circle' : 'i-lucide-ellipsis'"
      :disabled="pending"
      :ui="{ leadingIcon: pending ? 'animate-spin' : undefined }"
      aria-label="Change status"
      @click="sheetOpen = true"
    />
    <USlideover v-model:open="sheetOpen" side="bottom" title="Change status">
      <template #description>Now: {{ campaign.status.name }}</template>
      <template #body>
        <ul class="flex flex-col divide-y divide-surface-200 dark:divide-surface-700">
          <li v-for="t in transitions" :key="t.to">
            <button
              type="button"
              data-test="status-option"
              class="flex w-full items-start gap-3 py-3 text-left"
              @click="choose(t.to)"
            >
              <UIcon :name="t.meta.icon" class="mt-0.5 size-5 shrink-0" :class="severityIconClass(t.meta.severity)" aria-hidden="true" />
              <span class="flex min-w-0 flex-col">
                <span
                  data-test="status-option-label"
                  class="text-sm font-semibold"
                  :class="t.meta.severity === 'danger' ? 'text-rose-600 dark:text-rose-400' : 'text-surface-900 dark:text-surface-50'"
                >{{ t.label }}</span>
                <span class="text-[13px] text-surface-500 dark:text-surface-400">{{ t.meta.hint }}</span>
              </span>
            </button>
          </li>
        </ul>
      </template>
    </USlideover>
  </template>
  <template v-else-if="interactive">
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
