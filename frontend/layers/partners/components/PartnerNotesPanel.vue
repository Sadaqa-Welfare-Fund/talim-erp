<script setup lang="ts">
/**
 * PartnerNotesPanel — the partner's notes and its contacts' notes, in one feed.
 *
 * WHY A WRAPPER RATHER THAN LOGIC IN THE TAB STRIP. `NotesPanel` must not
 * discover relationships for itself — the endpoint ORs across the owner arrays
 * it is handed, and `note-api` withholds that reach from the server on purpose,
 * so a panel that went looking would be inventing it. Something has to name the
 * contacts, and it cannot be `PartnerDetailTabs`: that component mounts with the
 * page, so the roster would be fetched for every visitor including the ones who
 * never open Notes. A wrapper inside the tab is fetched when the tab is, which
 * is the rule every other panel here follows.
 *
 * NOTES ABOUT THE PEOPLE AT A PARTNER ARE NOTES ABOUT THE PARTNER. That is the
 * whole product argument; everything below is the cost of making it true without
 * lying about what is on screen.
 *
 * INACTIVE CONTACTS COUNT. `useContactRoster` omits `isActive` deliberately —
 * the `notes` capability holds that notes are never gated on the owner's state,
 * "a note is a record of fact and is often most valuable precisely then", and a
 * contact who has left is often the one whose notes explain why.
 *
 * READS FROM TWO, WRITES TO ONE. The create control inside `NotesPanel` stays
 * bound to the partner. A note about a contact is written from that contact's
 * page, where the record being written about is the page the author is on.
 *
 * A CONTACT WHO MOVES PARTNER TAKES THEIR NOTES ALONG, because the roster is
 * resolved as it stands now. Keeping them here would need to know which partner
 * the contact belonged to when each note was written, and nothing records that —
 * a `Note` stores a `ContactId`. Stated because it will otherwise read as a bug.
 */
import { useContactRoster } from '~~/layers/contacts/composables/useContactRoster'

const props = defineProps<{ partnerId: string, partnerName: string }>()

const { listContactIdsForPartner } = useContactRoster()

const contactIds = ref<string[]>([])
const rosterResolved = ref(false)

/**
 * The panel is held back until the roster answers, so it issues ONE request with
 * the whole filter rather than loading the partner's notes and then reloading
 * them wider — which would show a short feed, then a longer one, and move rows
 * under the reader's cursor.
 *
 * A FAILED ROSTER DOES NOT BLANK THE TAB. `useApi` has already surfaced the
 * error; falling through with no contact ids degrades to exactly the tab that
 * shipped before this change — the partner's own notes — which is a worse feed
 * than intended and a much better one than none.
 */
onMounted(async () => {
  try {
    contactIds.value = await listContactIdsForPartner(props.partnerId)
  }
  catch {
    contactIds.value = []
  }
  finally {
    rosterResolved.value = true
  }
})

/**
 * Absent rather than an empty map when the partner has no contacts, so the panel
 * takes its single-owner path — no owner chips on entries that all belong to the
 * same record.
 */
const relatedOwners = computed(() =>
  contactIds.value.length ? { contact: contactIds.value } : undefined,
)
</script>

<template>
  <div v-if="!rosterResolved" class="flex justify-center py-12">
    <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
  </div>

  <NotesPanel
    v-else
    owner-kind="partner"
    :owner-id="props.partnerId"
    :owner-name="props.partnerName"
    :related-owners="relatedOwners"
  />
</template>
