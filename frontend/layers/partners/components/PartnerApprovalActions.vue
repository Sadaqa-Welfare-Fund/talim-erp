<script setup lang="ts">
/**
 * PartnerApprovalActions — sets or revokes the partner's approval for new
 * projects, from the Approval card in the Compliance tab.
 *
 * IT SITS WITH THE DECISION IT CHANGES. This lived in the detail page's action
 * row, two folds above the only surface that records who approved the partner,
 * when, and on what reason — so a user who wanted to know what the current
 * approval rested on had to leave the button to find out. The header keeps the
 * approval chip and its provenance tooltip, so nothing about the STATE moved.
 *
 * Approval is a boolean, so exactly one action exists at any moment: there is
 * nothing to choose, and a toggle or selector would both misrepresent it as a
 * pending field and fire on a single stray click. One button, whose label and
 * severity follow `approvedForNewProjects`.
 *
 * APPROVING A DRAFT PARTNER ACTIVATES IT, right after the approval lands.
 * Someone who approves a partner for projects wants it in use, and a Draft
 * cannot take any — so activation rides on approval instead of being a step
 * of its own. Only Draft moves: a Suspended or Archived partner is restored
 * through Change Status, and revoking leaves the status as it is.
 *
 * The optional `reason` is offered in an anchored Popover rather than a modal —
 * one field does not justify an overlay, and anchoring keeps the field visibly
 * tied to the button that opened it.
 */
import type { PartnerDetail } from '~~/layers/partners/types/partner'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { toButtonColor } from '~~/layers/shared/utils/button-color'

const props = defineProps<{ partner: PartnerDetail }>()

const { hasPermission } = useMyAccess()
const toast = useAppToast()
const store = usePartnerStore()

const canManage = computed(() => hasPermission(srmPerm('partners', 'manage')))

/** The one action available, derived from the value rather than a rule table. */
const action = computed(() =>
  props.partner.approvedForNewProjects
    ? { approved: false, label: 'Revoke approval', icon: 'i-lucide-circle-x', severity: 'danger' as const, success: 'Approval revoked' }
    : { approved: true, label: 'Approve for projects', icon: 'i-lucide-circle-check', severity: 'secondary' as const, success: 'Partner approved' },
)

const panelOpen = ref(false)
const reason = ref('')
const pending = ref(false)

function onOpenChange(open: boolean) {
  // Start clean, so a note typed for an earlier decision can't be submitted
  // against this one.
  if (open) reason.value = ''
  panelOpen.value = open
}

async function submit() {
  if (pending.value) return
  const { approved, success } = action.value
  // Read before the write: the store adopts the returned partner.
  const activate = approved && props.partner.status?.id === 'Draft'
  const name = props.partner.name
  pending.value = true
  try {
    const res = await store.setApproval(props.partner.id, approved, reason.value.trim() || undefined)
    if (!res.isSuccess) return // useApi already surfaced the server's reason.
    panelOpen.value = false
    if (activate) {
      const activated = await store.changeStatus(props.partner.id, 'Active')
      // A rejected activation already toasted the server's reason; the
      // approval itself stands, so it is still announced.
      toast.success(activated.isSuccess ? 'Partner approved and activated' : success, name)
      return
    }
    toast.success(success, name)
  }
  finally {
    pending.value = false
  }
}
</script>

<template>
  <template v-if="canManage">
    <UPopover :open="panelOpen" @update:open="onOpenChange">
      <UButton
        :color="toButtonColor(action.severity)"
        variant="outline"
        :label="action.label"
        :icon="action.icon"
        :loading="pending"
        :disabled="pending"
      />

      <template #content>
        <div class="flex w-72 flex-col gap-2">
          <label for="approval-reason" class="text-xs font-semibold text-surface-700 dark:text-surface-300">
            Reason <span class="font-normal text-surface-400">(optional)</span>
          </label>
          <UTextarea
            id="approval-reason"
            v-model="reason"
            :rows="3"
            autoresize
            placeholder="Due diligence passed"
          />
          <div class="mt-1 flex justify-end gap-2">
            <UButton color="neutral" variant="ghost" label="Cancel" @click="panelOpen = false" />
            <UButton
              :label="action.label"
              :color="toButtonColor(action.severity === 'danger' ? 'danger' : undefined)"
              :loading="pending"
              @click="submit"
            />
          </div>
        </div>
      </template>
    </UPopover>
  </template>
</template>
