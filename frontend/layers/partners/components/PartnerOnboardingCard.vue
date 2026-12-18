<script setup lang="ts">
/**
 * PartnerOnboardingCard — the rail's onboarding block: four steps from prospect
 * to working partner, and the act that moves each one. The partner's analog of
 * `ProjectLifecycleCard`: segmented bar, then a vertical stepper whose boxes
 * hold a check once done and the step number while open.
 *
 * THE STEPS COME FROM `deriveOnboarding` — state, label (Done / Now / Pending,
 * or due diligence's own status when it carries one), meta line and count —
 * the same derivation the status strip reads, so the two cannot disagree.
 * This only draws them.
 *
 * EVERY OPEN STEP OFFERS ITS ACTION, not only the current one. The backend
 * orders none of them, so holding an action back until the earlier steps are
 * done would invent a rule the server does not have. The current step is
 * highlighted; that is guidance, not a gate.
 *
 * THE ACTIONS ARE THE EXISTING ONES, reused rather than restated:
 * - due diligence → "Record due diligence", a menu of the catalogue statuses.
 *   Its only write is `PUT /compliance`, a full replace, so the rest of the
 *   compliance slice is read off the partner as it stands (`formStateFrom`) and
 *   sent back unchanged (`buildCompliancePayload`) — only the status moves;
 * - MoU → `PartnerMouActions` (its confirm, its one-way latch);
 * - approval → `PartnerApprovalActions` (its optional reason). Approving a
 *   Draft partner also activates it, so there is no Activate step.
 *
 * IT NEVER FOLDS, on any screen or once complete.
 */
import type { DropdownMenuItem } from '@nuxt/ui'
import type { PartnerDetail } from '~~/layers/partners/types/partner'
import type { OnboardingStep, OnboardingStepState, OnboardingTone } from '~~/layers/partners/constants/partner-onboarding'
import { deriveOnboarding } from '~~/layers/partners/constants/partner-onboarding'
import { buildCompliancePayload, formStateFrom } from '~~/layers/partners/constants/partner-form'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ partner: PartnerDetail }>()

const { formatDate } = useAppFormatters()
const { hasPermission } = useMyAccess()
const toast = useAppToast()
const store = usePartnerStore()
const headingId = useId()

const canManage = computed(() => hasPermission(srmPerm('partners', 'manage')))
const onboarding = computed(() => deriveOnboarding(props.partner, formatDate))

const cat = useCataloguesStore()
onMounted(() => {
  if (canManage.value) cat.ensureLoaded(['dueDiligenceStatus'])
})

const savingDueDiligence = ref(false)
async function setDueDiligence(id: string) {
  if (id === props.partner.dueDiligenceStatus?.id || savingDueDiligence.value) return
  savingDueDiligence.value = true
  try {
    const payload = buildCompliancePayload({ ...formStateFrom(props.partner), dueDiligenceStatus: id })
    const res = await store.updateCompliance(props.partner.id, payload)
    // A rejection already toasted the server's reason; the partner keeps its status.
    if (res.isSuccess) toast.success('Due diligence updated', props.partner.name)
  }
  finally {
    savingDueDiligence.value = false
  }
}

/** `optionsWith`: a status since retired from the catalogue still shows as held. The held one is not offered again. */
const dueDiligenceItems = computed<DropdownMenuItem[]>(() =>
  cat.optionsWith('dueDiligenceStatus', props.partner.dueDiligenceStatus).map((o) => ({
    label: o.name,
    disabled: o.id === props.partner.dueDiligenceStatus?.id,
    onSelect: () => setDueDiligence(o.id),
  })),
)

/** Whether this step shows its action: open, a manager, and something to do. */
function hasAction(step: OnboardingStep): boolean {
  if (!canManage.value || step.state === 'done') return false
  return step.key !== 'profile'
}

const BOX: Record<OnboardingStepState, string> = {
  done: 'border-emerald-500 bg-emerald-500 text-white',
  current: 'border-2 border-amber-500 bg-amber-50 text-amber-700 dark:bg-amber-950/40 dark:text-amber-300',
  upcoming: 'border-surface-300 bg-surface-0 text-surface-400 dark:border-surface-600 dark:bg-surface-800',
}

const SEGMENT: Record<OnboardingStepState, string> = {
  done: 'bg-emerald-500',
  current: 'bg-amber-500',
  upcoming: 'bg-surface-200 dark:bg-surface-700',
}

const LABEL_TEXT: Record<OnboardingTone, string> = {
  success: 'text-emerald-600 dark:text-emerald-400',
  warn: 'text-amber-600 dark:text-amber-400',
  danger: 'text-red-600 dark:text-red-400',
  neutral: 'text-surface-400',
}
</script>

<template>
  <section :aria-labelledby="headingId" data-test="partner-onboarding">
    <div class="flex items-center justify-between gap-3">
      <h3 :id="headingId" class="flex items-center gap-2 text-2xs font-semibold uppercase tracking-wide text-surface-400">
        <UIcon name="i-lucide-route" aria-hidden="true" />
        {{ onboarding.complete ? 'Onboarding complete' : 'Onboarding' }}
      </h3>
      <span data-test="onboarding-count" class="text-xs font-semibold tabular-nums text-surface-500">
        {{ onboarding.doneCount }} of {{ onboarding.total }}
      </span>
    </div>

    <!-- Progress, one segment per step: green done, amber current. -->
    <div class="mt-3 flex gap-1" aria-hidden="true">
      <span
        v-for="s in onboarding.steps"
        :key="s.key"
        :data-segment="s.state"
        class="h-1 flex-1"
        :class="SEGMENT[s.state]"
      />
    </div>

    <ol class="mt-4">
      <li
        v-for="(s, i) in onboarding.steps"
        :key="s.key"
        class="flex gap-3"
        :data-step="s.key"
        :data-state="s.state"
        :aria-current="s.state === 'current' ? 'step' : undefined"
      >
        <div class="flex flex-col items-center">
          <span
            data-test="step-box"
            class="flex size-6 shrink-0 items-center justify-center border text-2xs font-bold"
            :class="BOX[s.state]"
          >
            <UIcon v-if="s.state === 'done'" name="i-lucide-check" class="text-xs" aria-hidden="true" />
            <template v-else>{{ s.n }}</template>
          </span>
          <span
            v-if="i < onboarding.steps.length - 1"
            class="my-1 w-0.5 flex-1"
            :class="s.state === 'done' ? 'bg-emerald-500' : 'bg-surface-200 dark:bg-surface-700'"
          />
        </div>

        <div class="min-w-0 flex-1 pb-4">
          <div class="flex items-baseline justify-between gap-2">
            <p
              class="text-sm font-semibold"
              :class="s.state === 'upcoming' ? 'text-surface-500 dark:text-surface-400' : 'text-surface-900 dark:text-surface-50'"
            >
              {{ s.title }}
            </p>
            <span data-test="step-label" class="whitespace-nowrap text-xs font-semibold" :class="LABEL_TEXT[s.tone]">
              {{ s.statusLabel }}
            </span>
          </div>
          <p v-if="s.meta" data-test="step-meta" class="mt-0.5 text-xs text-surface-500 dark:text-surface-400">{{ s.meta }}</p>

          <div v-if="hasAction(s)" class="mt-2">
            <UDropdownMenu v-if="s.key === 'dueDiligence'" :items="dueDiligenceItems" :content="{ align: 'start' }">
              <UButton
                color="neutral"
                variant="outline"
                size="sm"
                label="Record due diligence"
                trailing-icon="i-lucide-chevron-right"
                :loading="savingDueDiligence"
                :disabled="savingDueDiligence"
                class="max-md:min-h-11 max-md:w-full"
              />
            </UDropdownMenu>
            <PartnerMouActions v-else-if="s.key === 'mou'" :partner="partner" />
            <PartnerApprovalActions v-else-if="s.key === 'approval'" :partner="partner" />
          </div>
        </div>
      </li>
    </ol>
  </section>
</template>
