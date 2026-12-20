<script setup lang="ts">
/**
 * ContactPartnerPicker — an optional partner link for the contact form.
 *
 * Partners are a paged, searchable resource, not a catalogue, so they cannot be
 * poured into a Select (which would filter only the loaded page and hide the
 * rest). This is a UInputMenu backed by SERVER search: the first 20 when the
 * dropdown opens, then a debounced query as the search text changes.
 *
 * The fetch is deliberately ISOLATED — a direct `useApi()` call, NOT
 * `usePartnersStore`. That store is the /partners page singleton (filters,
 * pagination, stats); reusing it here would let the form mutate the list page.
 *
 * Emits only the selected partner's id (or undefined). Partner is optional, so
 * the field is clearable (empty the text) and free text never becomes an id:
 * the model only ever takes a listed partner.
 *
 * PERMISSIONS: this searches `/api/partners` (`srm:partners.read`) from inside
 * forms gated on something else — `srm:contacts.manage` here, `srm:projects.manage`
 * in the project form. Nothing makes those imply partner access: role→permission
 * mapping is a runtime full-replace over arbitrary key sets. So the field is gated
 * on `canRead('partners')` and disabled when the user lacks it, rather than firing
 * a request that a 403 would turn into a page eviction. `canRead` (read OR manage),
 * NOT the raw `read` key — `manage` implies `read`, and gating on `read` alone
 * would lock out a partner-manager.
 *
 * The fetch also uses the `soft` forbidden policy as the second line of defence:
 * grants are cached per session, so the gate can be stale while the server is not.
 * Soft means a 403 toasts and rejects here instead of navigating to /no-access and
 * destroying the user's half-filled form.
 */
import type { PartnerListItem, PartnersPage } from '~~/layers/partners/types/partner'
import { PARTNER_ROUTES } from '~~/layers/partners/constants/partner-routes'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'

const partnerId = defineModel<string | undefined>('partnerId')

// `initial` seeds the display in edit mode without a fetch (the read model's
// embedded `partner: { id, name }`). `label`/`required` let a REQUIRED consumer
// (the project form) reuse this optional-by-default picker: the defaults keep the
// contact form unchanged.
const props = withDefaults(
  defineProps<{
    initial?: { id: string, name: string } | null
    label?: string
    required?: boolean
    // Restrict results to partners a project can be assigned to (Active AND
    // approved for new projects). Off by default so the contact form still links
    // to any partner.
    assignableOnly?: boolean
    /**
     * Which partners the CALLER may choose. Everything still shows — the status
     * chip beside each row says why one is greyed — but an ineligible partner
     * cannot be selected.
     *
     * A predicate rather than another server filter, because the endpoint takes
     * ONE `status` value and the useful sets are unions ("Draft OR Active"). The
     * data needed is already on the row, so this costs no extra request.
     *
     * The rule lives with the CALLER: this control never learns what it is being
     * picked for.
     */
    eligible?: (partner: PartnerListItem) => boolean
    invalid?: boolean
  }>(),
  { initial: null, label: 'Partner', required: false, assignableOnly: false, eligible: undefined, invalid: false },
)

/** Everything is choosable unless the caller narrows it. */
function isDisabled(partner: PartnerListItem): boolean {
  return props.eligible ? !props.eligible(partner) : false
}

const PAGE_SIZE = 20

const { canRead } = useSrmAccess()
const canSearch = computed(() => canRead('partners'))

// AppStatusChip tones, keyed by the backend PartnerStatus values.
type Tone = 'primary' | 'success' | 'warn' | 'danger' | 'info' | 'neutral'
const statusTone: Record<string, Tone> = {
  Draft: 'neutral',
  Active: 'success',
  Suspended: 'warn',
  Archived: 'neutral',
}

// The selected value only needs id + name for the display and the id emit; a
// picked suggestion (a full PartnerListItem) is assignable to this shape. Seeded
// from `initial` in edit mode.
const selected = ref<{ id: string, name: string } | null>(props.initial ?? null)
const suggestions = ref<PartnerListItem[]>([])
const totalCount = ref(0)
const loading = ref(false)
const term = ref('')
const open = ref(false)

// An ineligible partner is listed but cannot be picked.
const items = computed(() => suggestions.value.map((p) => ({ ...p, disabled: isDisabled(p) })))

async function fetchPartners(term: string) {
  if (!canSearch.value) return
  loading.value = true
  try {
    const api = useApi()
    const page = await api.get<PartnersPage>(
      PARTNER_ROUTES.list,
      {
        ...(props.assignableOnly ? { status: 'Active', approvedForNewProjects: true } : {}),
        ...(term.trim() ? { search: term.trim() } : {}),
        pageNumber: 1,
        pageSize: PAGE_SIZE,
      },
      // Never evict the form over a partner lookup — see the permissions note above.
      { forbidden: 'soft' },
    )
    suggestions.value = page.items
    totalCount.value = page.totalCount
  }
  catch {
    // useApi already surfaced the error; leave the suggestions as they were.
  }
  finally {
    loading.value = false
  }
}

// Search when the dropdown opens and whenever the text changes while it is
// open, debounced so typing doesn't fire a request per keystroke. Closing
// resets the text, which must not fetch.
watchDebounced([term, open], ([q, isOpen]) => {
  if (isOpen) fetchPartners(q)
}, { debounce: 300 })

// Emptying the text clears the link, as the field is optional.
function onInput(event: Event) {
  if (!(event.target as HTMLInputElement).value) selected.value = null
}

// The input menu's model is typed as a list row; a seeded value carries only
// the id and label, which is all the display and the id emit read. Empty is
// passed as `null`, never `undefined`: the combobox underneath treats an
// `undefined` model as uncontrolled and would then ignore a clear made here.
const model = computed({
  get: () => selected.value as (typeof items.value)[number] | undefined,
  set: (v) => { selected.value = v ?? null },
})

// The model holds the selected OBJECT; mirror its id outward.
watch(selected, (p) => {
  partnerId.value = p?.id ?? undefined
})

function subtitle(p: PartnerListItem): string {
  return [p.partnerType?.name, p.address?.country?.name].filter(Boolean).join(' · ')
}
</script>

<template>
  <div class="flex flex-col gap-1">
    <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">
      {{ label }}<span v-if="required"> *</span>
      <span v-else class="font-normal text-surface-400">(optional)</span>
    </label>

    <UInputMenu
      v-model="model"
      v-model:search-term="term"
      v-model:open="open"
      :items="items"
      label-key="name"
      :loading="loading"
      :disabled="!canSearch"
      :placeholder="canSearch ? 'Search partners…' : 'Unavailable'"
      ignore-filter
      trailing-icon="i-lucide-chevron-down"
      :color="invalid ? 'error' : undefined"
      :highlight="invalid"
      class="w-full"
      @input="onInput"
    >
      <template #item="{ item }">
        <div class="flex w-full items-center justify-between gap-3 py-0.5" :class="item.disabled ? 'opacity-55' : ''">
          <div class="min-w-0">
            <p class="truncate text-[13px] font-medium text-surface-800 dark:text-surface-200">
              {{ item.name }}
            </p>
            <p class="truncate text-2xs text-surface-400">{{ subtitle(item) || '—' }}</p>
          </div>
          <AppStatusChip
            :tone="statusTone[item.status.id] ?? 'neutral'"
            :label="item.status.name"
          />
        </div>
      </template>

      <!-- Reveal the ceiling: 20 shown of N total, so a partner past the first
           page is never silently missing. -->
      <template #content-bottom>
        <p
          v-if="totalCount > suggestions.length"
          class="border-t border-surface-100 px-3 py-2 text-2xs text-surface-400 dark:border-surface-700"
        >
          Showing {{ suggestions.length }} of {{ totalCount }}. Type to narrow.
        </p>
      </template>
    </UInputMenu>

    <!-- Disabled, not hidden: hiding it would make the form look complete while
         quietly dropping the link, and when the field is REQUIRED it would leave
         an unsubmittable form with no visible cause. Name what is missing. -->
    <p v-if="!canSearch" class="flex items-start gap-1.5 text-2xs text-surface-400">
      <UIcon name="i-lucide-lock" class="mt-0.5 text-[10px]" />
      <span>
        You do not have access to view partners, so this field is unavailable.
        <template v-if="required">Ask an administrator for partner read access to continue.</template>
        <template v-else>The rest of the form works — the contact is simply saved without a partner link.</template>
      </span>
    </p>
  </div>
</template>
