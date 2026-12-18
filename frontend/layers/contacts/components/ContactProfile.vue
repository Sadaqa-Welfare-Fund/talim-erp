<script setup lang="ts">
/**
 * ContactProfile — the contact's facts, each said once: Reach, Details, Tags,
 * and a quiet record line. On a desktop it fills the rail under
 * `ContactIdentity`; on a phone it is the Profile tab.
 *
 * A contact holds little, so an empty field is not a "—" taking a row: for a
 * manager it is an "Add …" link to the edit form (the form is a full replace,
 * so there is no per-field write to call), and for anyone else it is left out.
 */
import type { ContactDetail } from '~~/layers/contacts/types/contact'
import { entity, entityIcon } from '~~/layers/shared/theme/tokens'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { telHref, whatsappHref } from '~~/layers/shared/utils/reach-links'

const props = defineProps<{ contact: ContactDetail }>()

const { hasPermission } = useMyAccess()
const { formatDate } = useAppFormatters()

const canManage = computed(() => hasPermission(srmPerm('contacts', 'manage')))
const editTo = computed(() => `/contacts/${props.contact.id}/edit`)

// Channel icons in the module colour, as on every detail identity card; grey
// once the contact is inactive.
const iconClass = computed(() => (props.contact.isActive ? entityIcon.contact : 'text-surface-400'))

type Channel = 'email' | 'phone' | 'whatsapp'
// `preferredChannel.id` is the ContactChannel code: Email | Phone | WhatsApp.
const preferred = computed<Channel | null>(() => {
  const id = props.contact.preferredChannel?.id?.toLowerCase()
  return id === 'email' || id === 'phone' || id === 'whatsapp' ? id : null
})

interface ReachLine {
  key: string
  channel: Channel
  icon: string
  value: string
  href: string
  copyLabel: string
  external?: boolean
  primary: boolean
}

const reach = computed<ReachLine[]>(() => {
  const c = props.contact
  const lines: ReachLine[] = []
  if (c.email) lines.push({ key: 'email', channel: 'email', icon: 'i-lucide-mail', value: c.email, href: `mailto:${c.email}`, copyLabel: 'email', primary: true })
  for (const m of c.additionalEmails) lines.push({ key: `email:${m}`, channel: 'email', icon: 'i-lucide-mail', value: m, href: `mailto:${m}`, copyLabel: 'email', primary: false })
  if (c.phone) lines.push({ key: 'phone', channel: 'phone', icon: 'i-lucide-phone', value: c.phone, href: telHref(c.phone), copyLabel: 'phone', primary: true })
  for (const p of c.additionalPhones) lines.push({ key: `phone:${p}`, channel: 'phone', icon: 'i-lucide-phone', value: p, href: telHref(p), copyLabel: 'phone', primary: false })
  if (c.whatsapp) lines.push({ key: 'whatsapp', channel: 'whatsapp', icon: 'i-tabler-brand-whatsapp', value: c.whatsapp, href: whatsappHref(c.whatsapp), copyLabel: 'WhatsApp', external: true, primary: true })
  return lines
})

// Channels a manager may still add, in the order the form asks for them.
const missingReach = computed(() => [
  ...(props.contact.email ? [] : [{ key: 'email', label: 'Add email' }]),
  ...(props.contact.phone ? [] : [{ key: 'phone', label: 'Add phone' }]),
  ...(props.contact.whatsapp ? [] : [{ key: 'whatsapp', label: 'Add WhatsApp' }]),
])

const location = computed(() =>
  // `.name`: city is a catalogue reference; joined raw it renders `[object Object]`.
  [props.contact.city?.name, props.contact.country?.name].filter(Boolean).join(' · '),
)
const languages = computed(() => props.contact.languages.map((l) => l.name).join(', '))

// The backend can send an unset `0001-01-01`; year <= 1 is no date.
const isSet = (iso: string | null) => !!iso && new Date(iso).getFullYear() > 1
const created = computed(() => (isSet(props.contact.createdOnUtc) ? formatDate(props.contact.createdOnUtc) : null))
const updated = computed(() => (isSet(props.contact.lastModifiedOnUtc) ? formatDate(props.contact.lastModifiedOnUtc) : null))

const label = 'text-2xs font-semibold uppercase tracking-wide text-surface-400'
const addClass = 'inline-flex items-center gap-1 text-[13px] font-medium text-primary-600 hover:underline dark:text-primary-400'
</script>

<template>
  <div class="flex flex-col divide-y divide-surface-200 dark:divide-surface-700">
    <!-- Reach -->
    <section aria-labelledby="profile-reach" class="py-4 first:pt-0">
      <h3 id="profile-reach" :class="label">Reach</h3>
      <ul class="mt-2 flex flex-col gap-1">
        <li
          v-for="line in reach"
          :key="line.key"
          :data-channel="line.channel"
          class="group flex min-h-8 min-w-0 items-center gap-2 text-[13px]"
        >
          <UIcon :name="line.icon" class="size-4 shrink-0" :class="iconClass" aria-hidden="true" />
          <a
            :href="line.href"
            :target="line.external ? '_blank' : undefined"
            :rel="line.external ? 'noopener noreferrer' : undefined"
            class="min-w-0 truncate text-surface-800 hover:text-primary-600 hover:underline dark:text-surface-100 dark:hover:text-primary-400"
            :class="{ 'tabular-nums': line.channel !== 'email' }"
          >{{ line.value }}</a>
          <span
            v-if="line.primary && line.channel === preferred"
            data-test="reach-preferred"
            class="shrink-0 px-1.5 py-0.5 text-2xs font-semibold uppercase tracking-wide"
            :class="entity.contact"
          >Preferred</span>
          <AppCopyButton :value="line.value" :label="line.copyLabel" hover-reveal class="ml-auto" />
        </li>
        <template v-if="canManage">
          <li v-for="m in missingReach" :key="m.key">
            <NuxtLink :to="editTo" :data-test="`add-${m.key}`" :class="addClass">{{ m.label }}</NuxtLink>
          </li>
        </template>
      </ul>
    </section>

    <!-- Details: only what is on file, plus the one gap worth a nudge. -->
    <section aria-labelledby="profile-details" class="py-4">
      <h3 id="profile-details" :class="label">Details</h3>
      <dl class="mt-2 grid grid-cols-[7rem_1fr] gap-x-3 gap-y-2 text-[13px]">
        <template v-if="contact.contactType">
          <dt class="text-surface-500 dark:text-surface-400">Type</dt>
          <dd data-test="detail-type" class="text-surface-800 dark:text-surface-100">{{ contact.contactType.name }}</dd>
        </template>
        <template v-if="location">
          <dt class="text-surface-500 dark:text-surface-400">Location</dt>
          <dd data-test="detail-location" class="text-surface-800 dark:text-surface-100">{{ location }}</dd>
        </template>
        <template v-if="languages">
          <dt class="text-surface-500 dark:text-surface-400">Languages</dt>
          <dd data-test="detail-languages" class="text-surface-800 dark:text-surface-100">{{ languages }}</dd>
        </template>
        <template v-if="contact.emergencyContact">
          <dt class="text-surface-500 dark:text-surface-400">Emergency</dt>
          <dd data-test="detail-emergency" class="text-surface-800 dark:text-surface-100">{{ contact.emergencyContact }}</dd>
        </template>
      </dl>
      <NuxtLink
        v-if="canManage && !contact.emergencyContact"
        :to="editTo"
        data-test="add-emergency"
        class="mt-2"
        :class="addClass"
      >Add emergency contact</NuxtLink>
    </section>

    <ContactTags :contact="contact" data-test="profile-tags" />

    <p v-if="created || updated" class="flex flex-col gap-0.5 py-4 text-2xs text-surface-400 last:pb-0">
      <span v-if="created" data-test="record-created">Created {{ created }}</span>
      <span v-if="updated" data-test="record-updated">Updated {{ updated }}</span>
    </p>
  </div>
</template>
