<script setup lang="ts">
/**
 * ContactIdentity — who the contact is and what can be done to them: avatar,
 * name, status and type, the role at the partner (the partner a link of its
 * own), and the manager's actions.
 *
 * It heads the profile rail on a desktop and the page on a phone (`compact`),
 * where it also carries one large button per way to reach the contact — the
 * reach list itself sits a tab away there.
 *
 * The Partner tab is gone (the role line already names and links the
 * partner), so unlinking moves here, into the More menu. `unlinkFromPartner`
 * adopts the updated contact into the store's `current`, so the role line and
 * the menu drop the partner without a refetch.
 */
import type { ContactDetail } from '~~/layers/contacts/types/contact'
import { useContactStore } from '~~/layers/contacts/stores/useContactStore'
import { entity } from '~~/layers/shared/theme/tokens'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { telHref, whatsappHref } from '~~/layers/shared/utils/reach-links'

const props = defineProps<{ contact: ContactDetail, compact?: boolean }>()

const { hasPermission } = useMyAccess()
const { initials } = useAppFormatters()
const confirm = useAppConfirm()
const toast = useAppToast()
const store = useContactStore()

const canManage = computed(() => hasPermission(srmPerm('contacts', 'manage')))

// The module colour, desaturated for an inactive contact — the detail's analog
// of the row-dimming the lists use.
const avatarClass = computed(() =>
  props.contact.isActive
    ? entity.contact
    : 'bg-surface-200 text-surface-500 dark:bg-surface-700 dark:text-surface-400',
)

const unlinking = ref(false)

function confirmUnlink() {
  const partner = props.contact.partner
  if (!partner) return
  confirm.require({
    header: `Unlink ${props.contact.name}?`,
    message: `This detaches the contact from ${partner.name}. The contact stays in the directory and can be linked to a partner again later.`,
    acceptLabel: 'Unlink',
    rejectLabel: 'Cancel',
    acceptProps: { severity: 'danger' },
    rejectProps: { severity: 'secondary', text: true },
    accept: () => void unlink(),
  })
}

async function unlink() {
  if (unlinking.value) return
  unlinking.value = true
  try {
    const res = await store.unlinkFromPartner(props.contact.id)
    if (res.isSuccess) toast.success('Contact unlinked', props.contact.name)
  }
  finally {
    unlinking.value = false
  }
}

const menuItems = computed(() =>
  props.contact.partner
    ? [{ label: 'Unlink from partner', icon: 'i-lucide-user-minus', color: 'error' as const, onSelect: confirmUnlink }]
    : [],
)

interface Quick { channel: string, label: string, icon: string, href: string | null, external?: boolean }
const quickReach = computed<Quick[]>(() => [
  { channel: 'email', label: 'Email', icon: 'i-lucide-mail', href: props.contact.email ? `mailto:${props.contact.email}` : null },
  { channel: 'phone', label: 'Call', icon: 'i-lucide-phone', href: props.contact.phone ? telHref(props.contact.phone) : null },
  { channel: 'whatsapp', label: 'WhatsApp', icon: 'i-tabler-brand-whatsapp', href: props.contact.whatsapp ? whatsappHref(props.contact.whatsapp) : null, external: true },
])
</script>

<template>
  <div>
    <!-- A page state, not just a chip: the text is the accessible signal. -->
    <div
      v-if="!contact.isActive"
      data-test="inactive-banner"
      class="mb-4 flex items-center gap-2 border border-surface-200 bg-surface-100 px-3 py-2 text-[13px] font-medium text-surface-600 dark:border-surface-700 dark:bg-surface-800 dark:text-surface-300"
    >
      <UIcon name="i-lucide-ban" class="text-sm text-surface-500 dark:text-surface-400" aria-hidden="true" />
      <span>This contact is inactive, hidden from active rosters</span>
    </div>

    <div class="flex items-start gap-3">
      <div
        class="flex shrink-0 items-center justify-center font-bold"
        :class="[avatarClass, compact ? 'size-14 text-xl' : 'size-16 text-2xl']"
        aria-hidden="true"
      >
        {{ initials(contact.name) }}
      </div>
      <div class="min-w-0 flex-1">
        <h2 class="text-lg font-bold leading-tight text-surface-900 dark:text-surface-50">{{ contact.name }}</h2>
        <div class="mt-1.5 flex flex-wrap items-center gap-1.5">
          <AppStatusChip
            :tone="contact.isActive ? 'success' : 'neutral'"
            :label="contact.isActive ? 'Active' : 'Inactive'"
          />
          <AppStatusChip v-if="contact.contactType" :accent="entity.contact" :label="contact.contactType.name" />
        </div>
      </div>
    </div>

    <ContactRoleLine :contact="contact" :stacked="compact" class="mt-3" />

    <div v-if="canManage" class="mt-4 flex flex-wrap items-center gap-2">
      <UButton
        :to="`/contacts/${contact.id}/edit`"
        color="neutral"
        variant="outline"
        icon="i-lucide-pencil"
        label="Edit contact"
      />
      <ContactStatusActions :contact="contact" />
      <UDropdownMenu v-if="menuItems.length" :items="menuItems" :content="{ align: 'end' }">
        <UButton
          color="neutral"
          variant="ghost"
          icon="i-lucide-ellipsis"
          aria-label="More actions"
          :loading="unlinking"
        />
      </UDropdownMenu>
    </div>

    <!-- Phone: one large target per channel; a missing one stays in place, disabled. -->
    <div v-if="compact" data-test="quick-reach" class="mt-4 grid grid-cols-3 gap-2">
      <template v-for="q in quickReach" :key="q.channel">
        <a
          v-if="q.href"
          :href="q.href"
          :data-channel="q.channel"
          :target="q.external ? '_blank' : undefined"
          :rel="q.external ? 'noopener noreferrer' : undefined"
          class="flex min-h-14 flex-col items-center justify-center gap-1 border border-primary-600 bg-primary-600 text-xs font-semibold text-white dark:border-primary-500 dark:bg-primary-500"
        >
          <UIcon :name="q.icon" class="size-5" aria-hidden="true" />
          {{ q.label }}
        </a>
        <button
          v-else
          type="button"
          disabled
          :data-channel="q.channel"
          :aria-label="`${q.label} not on file`"
          class="flex min-h-14 flex-col items-center justify-center gap-1 border border-dashed border-surface-300 text-xs font-semibold text-surface-400 dark:border-surface-600"
        >
          <UIcon :name="q.icon" class="size-5" aria-hidden="true" />
          {{ q.label }}
        </button>
      </template>
    </div>
  </div>
</template>
