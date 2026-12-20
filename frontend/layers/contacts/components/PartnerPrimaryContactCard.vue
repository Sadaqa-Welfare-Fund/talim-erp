<script setup lang="ts">
import { telHref } from '~~/layers/shared/utils/reach-links'
/**
 * PartnerPrimaryContactCard — the partner's DESIGNATED primary contact, shown
 * above the roster in the partner's Contacts tab.
 *
 * This is the partner's designation of ONE contact (`partner.primaryContact`),
 * which is NOT the same as a contact whose `contactType` is `Primary` — that is
 * a category several contacts may share. The eyebrow says "Primary contact" so
 * the designation is unmistakable, which is exactly the confusion the roster
 * avoided by rendering no type column while the designation was invisible.
 *
 * A designated primary that is INACTIVE is an operational problem — the partner
 * has nobody reachable on record — so it is called out rather than left to a
 * quiet chip.
 */
import type { PrimaryContact } from '~~/layers/partners/types/partner'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ contact: PrimaryContact | null, partnerId: string, writable: boolean }>()

const partner = usePartnerStore()
const confirm = useAppConfirm()
const toast = useAppToast()
const { initials } = useAppFormatters()
const { hasPermission } = useMyAccess()

const canManage = computed(() => hasPermission(srmPerm('partners', 'manage')))
const removing = ref(false)

// Clearing the designation removes only the pointer — the contact stays. The
// dialog says so, because "remove" on a person reads like deletion otherwise.
function confirmRemove() {
  const c = props.contact
  if (!c) return
  confirm.require({
    header: 'Remove primary contact?',
    message: `${c.name} will no longer be this partner's primary contact. The contact is NOT deleted. It stays in the list and can be made primary again later.`,
    acceptLabel: 'Remove as primary',
    rejectLabel: 'Cancel',
    acceptProps: { severity: 'danger' },
    rejectProps: { severity: 'secondary', text: true },
    accept: () => void remove(),
  })
}

async function remove() {
  if (removing.value) return
  removing.value = true
  try {
    const res = await partner.setPrimaryContact(props.partnerId, null)
    if (res.isSuccess) toast.success('Primary contact removed')
  }
  finally {
    removing.value = false
  }
}

const location = computed(() =>
  // `.name`, for the reason given in `ContactProfile`.
  [props.contact?.city?.name, props.contact?.country?.name].filter(Boolean).join(' · '),
)

/** Marks the address the contact prefers — same treatment as the roster. */
function prefers(channel: 'Email' | 'Phone'): boolean {
  return props.contact?.preferredChannel?.id === channel
}

// A star, not a "Preferred" chip — same marker the roster and the global list
// use. The tooltip + aria-label carry the meaning the words used to.
const markerIcon = 'i-tabler-star-filled'
const markerClass = 'shrink-0 text-[10px] text-primary-500 dark:text-primary-400'
</script>

<template>
  <div
    v-if="contact"
    class="mb-4 border border-surface-200 bg-surface-0 p-4 dark:border-surface-700 dark:bg-surface-800"
  >
    <div class="mb-3 flex items-center justify-between gap-2">
      <p class="text-2xs font-semibold uppercase tracking-widest text-surface-400">
        Primary contact
      </p>
      <!-- Gated on `writable` for the same reason the roster's "Make primary"
           is: clearing the designation is a change to a partner that accepts
           none. Same disable+tooltip treatment, so the two controls that touch
           the same field never disagree about whether it can be touched. -->
      <UTooltip v-if="canManage" :text="writable ? undefined : 'Suspended or archived partners cannot change their primary contact'" :content="{ side: 'left' }">
        <UButton
          color="neutral"
          variant="ghost"
          label="Remove"
          icon="i-lucide-x"
          :disabled="!writable"
          :loading="removing"
          @click="confirmRemove"
        />
      </UTooltip>
    </div>

    <div class="flex flex-wrap items-start justify-between gap-4">
      <div class="flex items-start gap-3">
        <div
          class="flex h-10 w-10 shrink-0 items-center justify-center bg-primary-500/10 text-[13px] font-bold text-primary-600 dark:text-primary-400"
        >
          {{ initials(contact.name) }}
        </div>
        <div class="min-w-0">
          <!-- Plain text, not a link: `/contacts/[id]` does not exist yet. -->
          <p class="truncate text-[13px] font-semibold text-surface-800 dark:text-surface-200">
            {{ contact.name }}
          </p>
          <p class="truncate text-2xs text-surface-400">{{ contact.jobTitle || '—' }}</p>
          <p v-if="location" class="mt-0.5 flex items-center gap-1.5 text-2xs text-surface-500 dark:text-surface-400">
            <UIcon name="i-lucide-map-pin" class="text-[10px] text-surface-400" />
            {{ location }}
          </p>
        </div>
      </div>

      <!-- Reach — same anatomy as the roster: the address is the point. -->
      <div class="space-y-0.5">
        <div class="group flex items-center gap-1.5">
          <a
            v-if="contact.email"
            :href="`mailto:${contact.email}`"
            class="flex min-w-0 items-center gap-1.5 text-[13px] text-primary-600 hover:underline dark:text-primary-400"
          >
            <UIcon name="i-lucide-mail" class="text-2xs text-surface-400" />
            <span class="truncate">{{ contact.email }}</span>
          </a>
          <span v-else class="flex items-center gap-1.5 text-[13px] text-surface-400">
            <UIcon name="i-lucide-mail" class="text-2xs" />—
          </span>
          <AppCopyButton v-if="contact.email" :value="contact.email" label="email" hover-reveal />
          <UTooltip v-if="contact.email && prefers('Email')" text="Preferred channel" :content="{ side: 'top' }">
            <UIcon :name="markerIcon" :class="markerClass" aria-label="Preferred channel" />
          </UTooltip>
        </div>

        <div class="group flex items-center gap-1.5">
          <a
            v-if="contact.phone"
            :href="telHref(contact.phone)"
            class="flex min-w-0 items-center gap-1.5 text-[13px] text-primary-600 hover:underline dark:text-primary-400"
          >
            <UIcon name="i-lucide-phone" class="text-2xs text-surface-400" />
            <span class="tabular-nums">{{ contact.phone }}</span>
          </a>
          <span v-else class="flex items-center gap-1.5 text-[13px] text-surface-400">
            <UIcon name="i-lucide-phone" class="text-2xs" />—
          </span>
          <AppCopyButton v-if="contact.phone" :value="contact.phone" label="phone" hover-reveal />
          <UTooltip v-if="contact.phone && prefers('Phone')" text="Preferred channel" :content="{ side: 'top' }">
            <UIcon :name="markerIcon" :class="markerClass" aria-label="Preferred channel" />
          </UTooltip>
        </div>
      </div>

      <AppStatusChip
        :tone="contact.isActive ? 'success' : 'neutral'"
        :label="contact.isActive ? 'Active' : 'Inactive'"
      />
    </div>

    <!-- A designated primary who is deactivated leaves the partner with no
         reachable contact of record — worth saying, not just chipping. -->
    <p
      v-if="!contact.isActive"
      class="mt-3 flex items-center gap-1.5 border-t border-surface-100 pt-3 text-2xs font-medium text-amber-600 dark:border-surface-700 dark:text-amber-400"
    >
      <UIcon name="i-lucide-triangle-alert" class="text-2xs" />
      This partner's primary contact is inactive. Consider designating another.
    </p>
  </div>

  <!-- Absence is information: no designation is a real state, not nothing. -->
  <div
    v-else
    class="mb-4 flex items-center gap-2 border border-dashed border-surface-200 px-4 py-3 text-[13px] text-surface-500 dark:border-surface-700 dark:text-surface-400"
  >
    <UIcon name="i-lucide-user" class="text-2xs text-surface-400" />
    No primary contact designated for this partner.
  </div>
</template>
