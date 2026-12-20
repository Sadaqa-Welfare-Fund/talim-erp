<script setup lang="ts">
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { srmReadGuard } from '~~/layers/shared/composables/useSrmAccess'

definePageMeta({
  title: 'Partner',
  subtitle: 'Partner profile and details',
  layout: 'dashboard',
  // Surfaces a back arrow in the topbar to the partners list.
  parent: { to: '/partners', label: 'Partners' },
  middleware: srmReadGuard('partners'),
})

const route = useRoute()
const id = computed(() => String(route.params.id))

// A desktop keeps the profile in a rail beside the tabs. A phone has no room
// beside, so the strip and the identity head the page and the rail's other
// blocks open the Overview tab. Same breakpoint as the project page.
const phone = useMediaQuery('(max-width: 767.98px)')

const { hasPermission } = useMyAccess()
const canManage = computed(() => hasPermission(srmPerm('partners', 'manage')))

const partner = usePartnerStore()
// `watch(immediate)` not `onMounted`: Router reuses this instance across
// `/partners/[id]` param changes (no `:key` on <NuxtPage>), so onMounted would
// not refire on an A→B navigation and the page would show stale data.
watch(id, (newId) => partner.fetchOne(newId), { immediate: true })

</script>

<template>
  <section class="space-y-5">
    <!-- Loading — a READ in flight, and `loading` now means only that: writes
         raise `saving` instead, so a mutation can no longer drop the tab strip
         into this branch mid-action and bring it back on Overview. `!current`
         is kept as a belt: `fetchOne` blanks the partner before it reads, so it
         holds whenever `loading` does, and it is what makes this branch state
         "no partner yet" rather than "a request is out". -->
    <div v-if="partner.loading && !partner.current" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <!-- Failed read, then not found -->
    <!-- The read failed (5xx, network) — not a missing record. An alert
         statement with a retry, never the not-found statement below. -->
    <AppFailedState
      v-else-if="!partner.current && partner.error && !partner.notFound"
      title="Partner could not be loaded"
      subtitle="The request did not complete, so this partner is not known to be missing. Try again."
      :retrying="partner.loading"
      @retry="partner.fetchOne(id)"
    />

    <AppEmptyState
      v-else-if="!partner.current"
      icon="i-lucide-triangle-alert"
      title="Partner not found"
      subtitle="This partner could not be loaded. It may not exist or you may not have access."
    />

    <!-- Loaded: the edit at the top right, as on the project page; then the
         profile rail beside the tabs, stacked until there is room for both.

         Approval is not an action here: it lives on the Approval card in the
         Compliance tab, next to its provenance. The identity keeps the approval
         chip, so the STATE still costs no clicks. Change status moved into the
         rail, beside the assessment readout. -->
    <!-- Loaded: phone. No Edit and no Change status, as on the project page. -->
    <template v-else-if="phone">
      <div class="flex flex-col border border-surface-200 bg-surface-0 dark:border-surface-700 dark:bg-surface-800">
        <PartnerStatusStrip :partner="partner.current" />
        <PartnerIdentity :partner="partner.current" compact class="p-4" />
      </div>
      <PartnerDetailTabs :partner="partner.current" compact />
    </template>

    <template v-else>
      <div v-if="canManage" data-test="partner-page-actions" class="flex flex-wrap justify-end gap-2">
        <UButton :to="`/partners/${partner.current.id}/edit`" color="neutral" variant="outline" icon="i-lucide-pencil" label="Edit partner" />
      </div>
      <div class="grid grid-cols-1 items-start gap-5 lg:grid-cols-[23rem_minmax(0,1fr)]">
        <aside
          data-test="partner-rail"
          aria-label="Partner profile"
          class="flex flex-col border border-surface-200 bg-surface-0 lg:sticky lg:top-4 dark:border-surface-700 dark:bg-surface-800"
        >
          <PartnerStatusStrip :partner="partner.current" />
          <div class="flex flex-col gap-3.5 p-5">
            <PartnerIdentity :partner="partner.current" />
            <div class="flex items-center justify-between gap-3">
              <!-- Gated twice on purpose: the button also hides itself when no
                   move is legal, but a reader should not mount it at all. -->
              <PartnerStatusActions v-if="canManage" :partner="partner.current" />
              <PartnerAssessmentScore :score="partner.current.assessmentScore" class="ml-auto" />
            </div>
          </div>
          <PartnerOnboardingCard :partner="partner.current" class="border-t border-surface-200 p-5 dark:border-surface-700" />
          <PartnerReach :partner="partner.current" class="border-t border-surface-200 p-5 dark:border-surface-700" />
          <!-- Tags: a bare rail section (its own py-4), as on the project rail. The
               divider is on the section, so a reader with no tags gets no stray rule. -->
          <PartnerTags :partner="partner.current" class="border-t border-surface-200 px-5 py-5! dark:border-surface-700" />
        </aside>
        <PartnerDetailTabs :partner="partner.current" class="min-w-0" />
      </div>
    </template>
  </section>
</template>
