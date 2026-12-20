<script setup lang="ts">
/**
 * ProjectCampaignPicker — an optional campaign link for the project form.
 *
 * A twin of `ContactPartnerPicker`: campaigns are a paged, searchable resource,
 * not a catalogue, so this is a UInputMenu backed by SERVER search — the first
 * page when the dropdown opens, then a debounced query as the text changes.
 *
 * The fetch is ISOLATED — a direct `useApi()` call, NOT `useCampaignsListStore` —
 * so picking a campaign here can never mutate the campaigns list page.
 *
 * Emits only the selected campaign's id (or undefined). Free text never becomes
 * an id (the model only ever takes a listed row). Campaign is required at
 * create — the consuming form validates it; this control just supplies the
 * value.
 *
 * PERMISSIONS: this searches `/api/campaigns` (`srm:campaigns.read`) from inside
 * the project form, which is gated on `srm:projects.manage` — the two do not imply
 * each other. Gated on `canRead('campaigns')` (read OR manage, since manage implies
 * read) and disabled without it, plus the `soft` forbidden policy so a stale-grant
 * 403 toasts instead of navigating to /no-access and destroying the draft. Campaign
 * is REQUIRED here, so the hint names the access to ask for.
 */
import type { CampaignListItem, CampaignsPage } from '~~/layers/campaigns/types/campaign'
import { CAMPAIGN_ROUTES } from '~~/layers/campaigns/constants/campaign-routes'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'

const campaignId = defineModel<string | undefined>('campaignId')

// Seeds the display in edit mode without a fetch.
const props = defineProps<{ initial?: { id: string, name: string } | null }>()

const PAGE_SIZE = 20

const { canRead } = useSrmAccess()
const canSearch = computed(() => canRead('campaigns'))

type Tone = 'primary' | 'success' | 'warn' | 'danger' | 'info' | 'neutral'
const statusTone: Record<string, Tone> = {
  Draft: 'neutral',
  Planned: 'info',
  Active: 'success',
  Completed: 'success',
  Archived: 'neutral',
}

const selected = ref<{ id: string, name: string } | null>(props.initial ?? null)
const suggestions = ref<CampaignListItem[]>([])
const totalCount = ref(0)
const loading = ref(false)

const term = ref('')
const open = ref(false)

async function fetchCampaigns(term: string) {
  if (!canSearch.value) return
  loading.value = true
  try {
    const api = useApi()
    const page = await api.get<CampaignsPage>(
      CAMPAIGN_ROUTES.list,
      {
        // A project links to a live campaign — only Active ones are offered here.
        status: 'Active',
        ...(term.trim() ? { search: term.trim() } : {}),
        pageNumber: 1,
        pageSize: PAGE_SIZE,
      },
      // Never evict the form over a campaign lookup — see the permissions note above.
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
  if (isOpen) fetchCampaigns(q)
}, { debounce: 300 })

// Emptying the text clears the selection, as it always has: only a listed
// row is ever a value, and no text is none.
function onInput(event: Event) {
  if (!(event.target as HTMLInputElement).value) selected.value = null
}

// The input menu's model is typed as a list row; a seeded value carries only
// the id and label, which is all the display and the id emit read. Empty is
// passed as `null`, never `undefined`: the combobox underneath treats an
// `undefined` model as uncontrolled and would then ignore a clear made here.
const model = computed({
  get: () => selected.value as CampaignListItem | undefined,
  set: (v) => { selected.value = v ?? null },
})

// The model holds the selected OBJECT; mirror its id outward.
watch(selected, (c) => {
  campaignId.value = c?.id ?? undefined
})

function subtitle(c: CampaignListItem): string {
  return c.campaignType?.name ?? ''
}
</script>

<template>
  <div class="flex flex-col gap-1">
    <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">
      Campaign *
    </label>

    <UInputMenu
      v-model="model"
      v-model:search-term="term"
      v-model:open="open"
      :items="suggestions"
      label-key="name"
      :loading="loading"
      :disabled="!canSearch"
      :placeholder="canSearch ? 'Search campaigns…' : 'Unavailable'"
      ignore-filter
      trailing-icon="i-lucide-chevron-down"
      class="w-full"
      @input="onInput"
    >
      <template #item="{ item }">
        <div class="flex w-full items-center justify-between gap-3 py-0.5">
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

      <template #content-bottom>
        <p
          v-if="totalCount > suggestions.length"
          class="border-t border-surface-100 px-3 py-2 text-2xs text-surface-400 dark:border-surface-700"
        >
          Showing {{ suggestions.length }} of {{ totalCount }}. Type to narrow.
        </p>
      </template>
    </UInputMenu>

    <!-- Disabled, not hidden. Campaign is required, so the form genuinely cannot be
         submitted — say why rather than leaving a dead field with no explanation. -->
    <p v-if="!canSearch" class="flex items-start gap-1.5 text-2xs text-surface-400">
      <UIcon name="i-lucide-lock" class="mt-0.5 text-[10px]" />
      <span>
        You do not have access to view campaigns, so this field is unavailable.
        Ask an administrator for campaign read access to continue.
      </span>
    </p>
  </div>
</template>
