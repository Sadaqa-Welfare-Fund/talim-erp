<script setup lang="ts">
import { telHref } from '~~/layers/shared/utils/reach-links'
/**
 * PartnerContactsPanel — a partner's people, as a paged roster.
 *
 * A table, because a roster is read to find ONE person and numbered pages are
 * addressable. Paging is `AppPaginator` beneath the table rather than the
 * DataTable's built-in one, so this panel, Projects, and the audit timeline
 * carry the identical control — the timeline cannot use DataTable's, so the
 * table panels give theirs up to match rather than the other way round.
 *
 * The Reach column is the point of the whole panel. Someone opening Contacts
 * came to email or call, so email and phone are links, not text to copy.
 */
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import type { Contact } from '~~/layers/contacts/types/contact'
import { useContactsStore } from '~~/layers/contacts/stores/useContactsStore'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'
import type { AppDataTableColumn } from '~~/layers/shared/components/AppDataTable.vue'

const props = defineProps<{ partnerId: string, partnerName: string, writable: boolean }>()

const contacts = useContactsStore()
const partner = usePartnerStore()
const toast = useAppToast()
const { initials } = useAppFormatters()
const { hasPermission } = useMyAccess()

// Below md the roster is a list of tappable rows: a five-column table does not
// fit a phone, and a row is what a thumb aims at.
const phone = useMediaQuery('(max-width: 767.98px)')

/** The whole row opens the contact, not only its name. */
function openContact(data: Contact) {
  return navigateTo(`/contacts/${data.id}`)
}

/**
 * The row's secondary errands on a phone — notes and the primary designation —
 * folded into one menu beside the row, so the row itself stays one tap target.
 */
function phoneMenu(data: Contact) {
  const items: { label: string, icon: string, disabled?: boolean, onSelect: () => void }[] = []
  if (canReadNotes.value)
    items.push({ label: 'Notes', icon: 'i-lucide-message-square', onSelect: () => { notesFor.value = data } })
  if (canManagePartner.value && data.isActive && data.id !== primaryContactId.value)
    items.push({ label: 'Make Primary', icon: 'i-lucide-star', disabled: !props.writable, onSelect: () => { makePrimary(data) } })
  return items
}

// ── Quick-create (a CONTACT mutation) ────────────────────────────────────────
// Gated on contacts.manage, matching the create page: this posts a contact, it
// does not touch the partner. The modal creates the contact already linked to
// this partner and does NOT navigate, so the user stays on the tab they came to.
const canManageContacts = computed(() => hasPermission(srmPerm('contacts', 'manage')))
const createOpen = ref(false)

// ── Notes, read from the roster ──────────────────────────────────────────────
/**
 * A contact's notes, reachable without leaving the partner.
 *
 * GATED ON NOTES, NOT ON CONTACTS. They are separate permissions, and the Notes
 * tab of every detail strip already answers to `canRead('notes')`. Somebody who
 * may see this roster may not be allowed to read notes, and offering the button
 * anyway would open a dialog onto a 403.
 *
 * SHOWN ON EVERY ROW, including contacts with none. Knowing which have notes
 * before you ask would take one request per row, or one unbounded request whose
 * paging would hide older notes and hide the button on exactly the contacts most
 * worth reading. An empty result is not a failure here — it is the same empty
 * state the Notes tab shows on any fresh record, and it is where the first note
 * gets written.
 *
 * The panel is the SAME parameterised component the five detail strips mount,
 * pointed at a contact. Its store is a singleton and that is safe only because
 * exactly one `NotesPanel` is ever alive: the tab strips are lazy, so the
 * partner's own Notes tab is unmounted while this tab is open, and the dialog
 * unmounts its panel on close. A second panel alive at the same time would
 * share `items`, `owner` and `query` with this one.
 */
const { canRead } = useSrmAccess()
const canReadNotes = computed(() => canRead('notes'))

/** The contact whose notes are being read, or null. */
const notesFor = ref<Contact | null>(null)
/** The contact a note is being written against, or null. */
const creatingNoteFor = ref<Contact | null>(null)

/**
 * ONE OVERLAY AT A TIME. The panel is told to defer creation, so its trigger
 * asks rather than opening a second modal on top of this dialog — a stack where
 * the reader has two things to dismiss and the wrong one takes the click.
 *
 * The listing closes and the create modal takes its place.
 */
function onCreateRequest() {
  creatingNoteFor.value = notesFor.value
  notesFor.value = null
}

/**
 * Back to the listing when creation ends, WHETHER OR NOT a note was written.
 *
 * Someone reading a contact's notes who starts one and changes their mind was
 * still reading notes; dropping them on the roster would lose the place they
 * were in. And on success the listing remounts, so it reloads and the new note
 * is the first thing they see.
 */
function onCreateClosed() {
  notesFor.value = creatingNoteFor.value
  creatingNoteFor.value = null
}

// ── Primary-contact designation (a PARTNER mutation) ─────────────────────────
// The current primary is derived from the partner detail store — the roster's
// `Contact` items carry no primary flag. Gated separately: setting the primary
// touches the partner, not the contact.
const canManagePartner = computed(() => hasPermission(srmPerm('partners', 'manage')))
const primaryContactId = computed(() => partner.current?.primaryContact?.id ?? null)
const settingPrimaryId = ref<string | null>(null)

/**
 * Creating a contact here refetches the PARTNER as well as reloading the
 * roster. The modal's rows carry no language field at all, so a contact born
 * here can never move the partner's derived language set today — but the
 * refetch stays unconditional as a general staleness guard rather than
 * something wired to this one derivation: the partner is whatever else is
 * displayed alongside its contacts, and the cheapest way to keep it honest
 * after any contact mutation here is to just re-ask for it, no matter which
 * fields would or wouldn't have moved it this time.
 *
 * THE PARTNER IS REFETCHED WHOLE, never merged — a client reconstructing a
 * server-derived figure locally is one bad edge case away from drifting, so a
 * figure the server derives is one to ask the server for.
 *
 * The two requests are independent, so they go together.
 */
function onContactCreated() {
  return Promise.all([
    contacts.loadFor(props.partnerId),
    partner.fetchOne(props.partnerId),
  ])
}

async function makePrimary(data: Contact) {
  if (settingPrimaryId.value) return
  settingPrimaryId.value = data.id
  try {
    const res = await partner.setPrimaryContact(props.partnerId, data.id)
    // Success adopts the partner; the card and this marker both re-derive from
    // `partner.current` — no roster refetch. Failure already toasted + resynced.
    if (res.isSuccess) toast.success('Primary contact set', data.name)
  }
  finally {
    settingPrimaryId.value = null
  }
}

// The tab strip is lazy, so this component mounts each time the tab is opened —
// which is what keeps the roster current after a contact changes elsewhere.
onMounted(() => contacts.loadFor(props.partnerId))

/**
 * The contact's preferred channel marks the address it refers to, rather than
 * occupying a cell that restates the channel's name beside the address it names.
 * It answers "which of these do I use", so it belongs on the details themselves.
 *
 * Only Email and Phone have an address on this row. A contact preferring
 * WhatsApp or SMS — or recording no preference — marks nothing: a marker on the
 * wrong line would be worse than none.
 */
function prefers(data: Contact, channel: 'Email' | 'Phone'): boolean {
  return data.preferredChannel?.id === channel
}

// A star, not a "Preferred" chip: the marker only has to say WHICH address the
// contact prefers, and a chip per row costs real width in the Reach column. The
// tooltip + aria-label carry the meaning the words used to — an unlabelled icon
// would trade space for information. Still deliberately not an AppStatusChip:
// this is a quiet annotation on an address, not a status of the contact, and it
// must not compete with the Active/Inactive chip that is one.
const markerIcon = 'i-tabler-star-filled'
const markerClass = 'shrink-0 text-[10px] text-primary-500 dark:text-primary-400'

// Inactive rows are dimmed AND carry an Inactive chip. The chip is what carries
// the meaning — opacity alone fails anyone who cannot perceive the contrast
// difference, so it reinforces rather than communicates.
function rowClass(data: Contact) {
  return data.isActive ? undefined : 'opacity-55'
}

const emptySubtitle = computed(() => contacts.includesInactive
  ? 'This partner has no contacts on record.'
  : 'This partner has no active contacts. Turn on “Include inactive” to see retired ones.')

const includeInactive = computed({
  get: () => contacts.includesInactive,
  set: (v: boolean) => { contacts.setActiveFilter(v) },
})

/**
 * `notes` and `primary` carry no header text — matching the PrimeVue columns'
 * absent `header` prop, which rendered a blank `<th>` for a right-aligned
 * action column.
 */
const columns = computed<AppDataTableColumn[]>(() => [
  { key: 'contact', header: 'Contact' },
  { key: 'reach', header: 'Reach' },
  { key: 'status', header: 'Status' },
  ...(canReadNotes.value ? [{ key: 'notes', class: '!text-right !w-px' }] : []),
  { key: 'primary', class: '!text-right' },
])
</script>

<template>
  <div>
    <div class="mb-4 flex flex-wrap items-center justify-between gap-3">
      <p class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">
        {{ contacts.totalCount }} {{ contacts.totalCount === 1 ? 'contact' : 'contacts' }}
      </p>
      <div class="flex items-center gap-3">
        <div class="flex items-center gap-2">
          <label for="include-inactive" class="text-xs text-surface-500 dark:text-surface-400">
            Include inactive
          </label>
          <USwitch id="include-inactive" v-model="includeInactive" />
        </div>
        <UButton
          v-if="canManageContacts"
          label="New Contact"
          icon="i-lucide-plus"
          @click="createOpen = true"
        />
      </div>
    </div>

    <!-- Pre-linked to this partner, so the modal shows a read-only banner instead
         of the partner picker. `created` refreshes in place — no navigation, the
         user stays on the tab. -->
    <ContactCreateModal
      v-model:visible="createOpen"
      :partner-id="partnerId"
      :partner-name="partnerName"
      @created="onContactCreated"
    />

    <!-- PHONE: one row per contact, the row a link; email and call sit beside
         it as their own tap targets (a link inside a link is invalid and would
         steal the row's tap), and the rarer errands go in a menu. -->
    <template v-if="phone">
      <div v-if="!contacts.items.length">
        <div v-if="contacts.loading" class="flex flex-col" aria-busy="true">
          <USkeleton v-for="n in 3" :key="n" class="my-2 h-12" />
        </div>
        <AppEmptyState v-else compact icon="i-lucide-users" title="No contacts yet" :subtitle="emptySubtitle" />
      </div>
      <ul v-else class="border-t border-surface-100 dark:border-surface-800">
        <li
          v-for="c in contacts.items"
          :key="c.id"
          class="flex items-center gap-1 border-b border-surface-100 dark:border-surface-800"
          :class="rowClass(c)"
        >
          <NuxtLink
            :to="`/contacts/${c.id}`"
            data-testid="contact-phone-row"
            :aria-label="`Open ${c.name}`"
            class="flex min-h-16 min-w-0 flex-1 items-center gap-3 py-2.5 active:bg-primary-50 focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-primary-600 dark:active:bg-primary-950"
          >
            <span
              aria-hidden="true"
              class="flex size-9 shrink-0 items-center justify-center bg-primary-500/10 text-xs font-bold text-primary-600 dark:text-primary-400"
            >
              {{ initials(c.name) }}
            </span>
            <span class="flex min-w-0 flex-col gap-0.5">
              <span class="flex min-w-0 items-center gap-1.5">
                <span class="truncate text-[15px] font-semibold text-surface-900 dark:text-surface-50">{{ c.name }}</span>
                <UIcon
                  v-if="c.id === primaryContactId"
                  name="i-tabler-star-filled"
                  class="size-3 shrink-0 text-primary-500"
                  aria-label="Primary contact"
                />
                <AppStatusChip v-if="!c.isActive" tone="neutral" label="Inactive" />
              </span>
              <span class="truncate text-xs text-surface-500 dark:text-surface-400">{{ c.jobTitle || '—' }}</span>
              <span v-if="c.city || c.country" class="flex min-w-0 items-center gap-1 text-xs text-surface-400">
                <UIcon name="i-lucide-map-pin" class="size-3 shrink-0" aria-hidden="true" />
                <span class="truncate">{{ [c.city?.name, c.country?.name].filter(Boolean).join(', ') }}</span>
              </span>
            </span>
          </NuxtLink>

          <div data-testid="contact-phone-actions" class="flex shrink-0 items-center">
            <a
              v-if="c.email"
              :href="`mailto:${c.email}`"
              :aria-label="`Email ${c.name}`"
              class="flex size-10 items-center justify-center text-primary-600 active:bg-primary-50 dark:text-primary-400 dark:active:bg-primary-950"
            >
              <UIcon name="i-lucide-mail" class="size-5" />
            </a>
            <a
              v-if="c.phone"
              :href="telHref(c.phone)"
              :aria-label="`Call ${c.name}`"
              class="flex size-10 items-center justify-center text-primary-600 active:bg-primary-50 dark:text-primary-400 dark:active:bg-primary-950"
            >
              <UIcon name="i-lucide-phone" class="size-5" />
            </a>
            <UDropdownMenu v-if="phoneMenu(c).length" :items="phoneMenu(c)" :content="{ align: 'end' }">
              <UButton
                color="neutral"
                variant="ghost"
                icon="i-lucide-ellipsis-vertical"
                class="size-10 justify-center"
                :aria-label="`More for ${c.name}`"
                :loading="settingPrimaryId === c.id"
              />
            </UDropdownMenu>
          </div>
        </li>
      </ul>
    </template>

    <AppDataTable
      v-else
      :value="contacts.items"
      :loading="contacts.loading"
      lazy
      :row-class="rowClass"
      variant="bare"
      data-key="id"
      :columns="columns"
      row-hover
      @row-click="openContact($event.data as Contact)"
    >
      <template #empty>
        <AppEmptyState compact icon="i-lucide-users" title="No contacts yet" :subtitle="emptySubtitle" />
      </template>

      <template #contact-cell="{ row: data }: { row: Contact }">
        <div class="flex items-center gap-2.5">
          <div
            class="flex h-7 w-7 shrink-0 items-center justify-center bg-primary-500/10 text-2xs font-bold text-primary-600 dark:text-primary-400"
          >
            {{ initials(data.name) }}
          </div>
          <div class="min-w-0">
            <NuxtLink
              :to="`/contacts/${data.id}`"
              class="block truncate text-[13px] font-semibold text-surface-800 hover:text-primary-600 hover:underline dark:text-surface-200 dark:hover:text-primary-400"
            >
              {{ data.name }}
            </NuxtLink>
            <p class="truncate text-2xs text-surface-400">{{ data.jobTitle || '—' }}</p>
          </div>
        </div>
      </template>

      <template #reach-cell="{ row: data }: { row: Contact }">
        <div class="space-y-0.5">
          <!-- The marker sits outside the anchor: it labels the address, so it
               should not become part of the link's text or target. -->
          <div class="group flex items-center gap-1.5">
            <a
              v-if="data.email"
              :href="`mailto:${data.email}`"
              class="flex min-w-0 items-center gap-1.5 text-[13px] text-primary-600 hover:underline dark:text-primary-400"
            >
              <UIcon name="i-lucide-mail" class="text-2xs text-surface-400" />
              <span class="truncate">{{ data.email }}</span>
            </a>
            <span v-else class="flex items-center gap-1.5 text-[13px] text-surface-400">
              <UIcon name="i-lucide-mail" class="text-2xs" />—
            </span>
            <AppCopyButton v-if="data.email" :value="data.email" label="email" hover-reveal />
            <UTooltip v-if="data.email && prefers(data, 'Email')" text="Preferred channel" :content="{ side: 'top' }">
              <UIcon :name="markerIcon" :class="markerClass" aria-label="Preferred channel" />
            </UTooltip>
          </div>

          <div class="group flex items-center gap-1.5">
            <a
              v-if="data.phone"
              :href="telHref(data.phone)"
              class="flex min-w-0 items-center gap-1.5 text-[13px] text-primary-600 hover:underline dark:text-primary-400"
            >
              <UIcon name="i-lucide-phone" class="text-2xs text-surface-400" />
              <span class="tabular-nums">{{ data.phone }}</span>
            </a>
            <span v-else class="flex items-center gap-1.5 text-[13px] text-surface-400">
              <UIcon name="i-lucide-phone" class="text-2xs" />—
            </span>
            <AppCopyButton v-if="data.phone" :value="data.phone" label="phone" hover-reveal />
            <UTooltip v-if="data.phone && prefers(data, 'Phone')" text="Preferred channel" :content="{ side: 'top' }">
              <UIcon :name="markerIcon" :class="markerClass" aria-label="Preferred channel" />
            </UTooltip>
          </div>
        </div>
      </template>

      <!-- No Type column. `contactType` is a category several contacts can
           share, while the partner's own `primaryContact` names ONE contact —
           now answered directly by the Primary contact card above this roster.
           A "Primary" chip here would compete with that card and re-open the
           very ambiguity it resolves. -->

      <template #status-cell="{ row: data }: { row: Contact }">
        <AppStatusChip
          :tone="data.isActive ? 'success' : 'neutral'"
          :label="data.isActive ? 'Active' : 'Inactive'"
        />
      </template>

      <!-- Notes, per row. Left of the primary action because reading is the
           commoner errand and the destructive-ish one should not be first. -->
      <template #notes-cell="{ row: data }: { row: Contact }">
        <!-- Labelled, matching "Make primary" beside it. An icon alone in a
             roster row is a guess the reader has to make on hover. -->
        <UButton
          color="neutral"
          variant="ghost"
          label="Notes"
          icon="i-lucide-message-square"
          :aria-label="`Notes for ${data.name}`"
          @click="notesFor = data"
        />
      </template>

      <!-- Primary-contact action, right-aligned. The current primary is a badge,
           not a button; active others offer "Make primary"; inactive contacts
           offer nothing (a primary must be reachable). -->
      <template #primary-cell="{ row: data }: { row: Contact }">
        <span
          v-if="data.id === primaryContactId"
          class="inline-flex items-center gap-1 text-2xs font-semibold text-primary-600 dark:text-primary-400"
        >
          <UIcon name="i-tabler-star-filled" class="text-[10px]" />
          Primary
        </span>
        <UTooltip v-else-if="canManagePartner && data.isActive" :text="writable ? undefined : 'Suspended or archived partners cannot change their primary contact'" :content="{ side: 'left' }">
          <UButton
            color="neutral"
            variant="ghost"
            label="Make Primary"
            icon="i-lucide-star"
            :disabled="!writable"
            :loading="settingPrimaryId === data.id"
            @click="makePrimary(data)"
          />
        </UTooltip>
        <UTooltip v-else-if="canManagePartner && !data.isActive" text="Activate to set as primary" :content="{ side: 'left' }">
          <UIcon
            name="i-lucide-star"
            class="text-2xs text-surface-300 dark:text-surface-600"
            aria-label="Inactive contact cannot be made primary" />
        </UTooltip>
      </template>
    </AppDataTable>

    <AppPaginator
      :rows="contacts.query.pageSize"
      :total-records="contacts.totalCount"
      :page-number="contacts.query.pageNumber"
      @page="contacts.setPage($event)"
    />

    <!-- Whose notes these are has to be unmissable. Three owners are in play at
         once here — a partner's page, its contacts tab, one contact's notes —
         and a note written against the wrong one lands in a record almost
         nobody opens. The name is in the header, and `NotesPanel` carries it
         into its own create trigger.

         `v-if` rather than `v-show`: the panel loads its owner on mount, and it
         must not stay alive holding the singleton store after this closes. -->
    <UModal
      v-if="notesFor"
      :open="true"
      :title="`Notes · ${notesFor.name}`"
      class="sm:max-w-[42rem]"
      :content="keepOpenOnOutsideClick"
      @update:open="notesFor = null"
    >
      <template #body>
        <NotesPanel
          owner-kind="contact"
          :owner-id="notesFor.id"
          :owner-name="notesFor.name"
          defer-create
          @create-request="onCreateRequest"
        />
      </template>
    </UModal>

    <!-- Mounted by the HOST, so it replaces the listing rather than covering
         it. Closing it, saved or not, puts the listing back. -->
    <NoteCreateModal
      v-if="creatingNoteFor"
      :visible="true"
      owner-kind="contact"
      :owner-id="creatingNoteFor.id"
      :owner-name="creatingNoteFor.name"
      @update:visible="onCreateClosed"
    />
  </div>
</template>
