<script setup lang="ts">
/**
 * ProjectPicker — pick a project to attach something to.
 *
 * A twin of `ProjectCampaignPicker` and `ContactPartnerPicker`: projects are a
 * paged, searchable resource, not a catalogue, so this is a UInputMenu backed
 * by SERVER search — the first page when the dropdown opens, then a debounced
 * query as the text changes.
 *
 * The fetch is ISOLATED — a direct `useApi()` call, NOT `useProjectsListStore`
 * or `useProjectsStore` — so picking a project here can never mutate the
 * projects list page or an embedded panel.
 *
 * Emits only the selected project's id (or undefined). Free text never becomes
 * an id (the model only ever takes a listed row).
 *
 * PERMISSIONS: this searches `/api/projects` (`srm:projects.read`) from inside a
 * form gated on some other resource's manage — the two do not imply each other.
 * Gated on `canRead('projects')` and disabled without it, plus the `soft`
 * forbidden policy so a stale-grant 403 toasts instead of navigating to
 * /no-access and destroying the caller's draft.
 */
import type { Project, ProjectPage } from '~~/layers/projects/types/project'
import { PROJECT_ROUTES } from '~~/layers/projects/constants/project-routes'
import { statusTone } from '~~/layers/projects/constants/project-status'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'

const projectId = defineModel<string | undefined>('projectId')

// Seeds the display without a fetch when a value is already held.
const props = withDefaults(
  defineProps<{
    initial?: { id: string, name: string } | null
    invalid?: boolean
    /**
     * Which projects the CALLER may choose. Everything still shows — the status
     * chip and the paused marker say why one is greyed — but an ineligible
     * project cannot be selected.
     *
     * A predicate rather than a server filter, because the endpoint takes ONE
     * `status` value and the useful set here is an exclusion of three, while
     * `isPaused` is a separate axis it cannot filter on at all. Both fields are
     * already on the list row, so this costs no extra request.
     *
     * The rule lives with the CALLER: this control never learns what it is being
     * picked for.
     */
    eligible?: (project: Project) => boolean
  }>(),
  { initial: null, invalid: false, eligible: undefined },
)

/** Everything is choosable unless the caller narrows it. */
function isDisabled(project: Project): boolean {
  return props.eligible ? !props.eligible(project) : false
}

const PAGE_SIZE = 20

const { canRead } = useSrmAccess()
const canSearch = computed(() => canRead('projects'))

// Held under the list rows' own label key, so a seeded value and a picked
// row display the same way.
const selected = ref<{ id: string, title: string } | null>(
  props.initial ? { id: props.initial.id, title: props.initial.name } : null,
)
const suggestions = ref<Project[]>([])
const totalCount = ref(0)
const loading = ref(false)

const term = ref('')
const open = ref(false)

// An ineligible project is listed but cannot be picked.
const items = computed(() => suggestions.value.map((p) => ({ ...p, disabled: isDisabled(p) })))

async function fetchProjects(term: string) {
  if (!canSearch.value) return
  loading.value = true
  try {
    const api = useApi()
    // `search` matches the code OR the title, which is what people quote.
    const page = await api.get<ProjectPage>(
      PROJECT_ROUTES.list,
      {
        ...(term.trim() ? { search: term.trim() } : {}),
        pageNumber: 1,
        pageSize: PAGE_SIZE,
      },
      // Never evict the form over a project lookup — see the permissions note.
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
  if (isOpen) fetchProjects(q)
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
  get: () => selected.value as (typeof items.value)[number] | undefined,
  set: (v) => { selected.value = v ?? null },
})

// The model holds the selected OBJECT; mirror its id outward.
watch(selected, (p) => {
  projectId.value = p?.id ?? undefined
})
</script>

<template>
  <div class="flex flex-col gap-1">
    <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Project *</label>

    <UInputMenu
      v-model="model"
      v-model:search-term="term"
      v-model:open="open"
      :items="items"
      label-key="title"
      :loading="loading"
      :disabled="!canSearch"
      :placeholder="canSearch ? 'Search projects…' : 'Unavailable'"
      ignore-filter
      trailing-icon="i-lucide-chevron-down"
      :color="invalid ? 'error' : undefined"
      :highlight="invalid"
      class="w-full"
      @input="onInput"
    >
      <template #item="{ item }">
        <div
          class="flex w-full items-center justify-between gap-3 py-0.5"
          :class="item.disabled ? 'opacity-55' : ''"
        >
          <div class="min-w-0">
            <p class="truncate text-[13px] font-medium text-surface-800 dark:text-surface-200">
              {{ item.title }}
            </p>
            <p class="truncate font-mono text-2xs text-surface-400">{{ item.code }}</p>
          </div>
          <div class="flex shrink-0 items-center gap-1.5">
            <!-- Pause is a SEPARATE axis with no chip of its own, so a paused
                 project would otherwise be greyed with nothing saying why. -->
            <UTooltip v-if="item.isPaused" text="Paused" :content="{ side: 'top' }">
              <UIcon
                name="i-lucide-circle-pause"
                class="text-2xs text-amber-500"
                aria-label="Paused" />
            </UTooltip>
            <AppStatusChip
              v-if="item.status"
              :tone="statusTone(item.status.id)"
              :label="item.status.name"
            />
          </div>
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

    <!-- Disabled, not hidden. Say why rather than leaving a dead field. -->
    <p v-if="!canSearch" class="flex items-start gap-1.5 text-2xs text-surface-400">
      <UIcon name="i-lucide-lock" class="mt-0.5 text-[10px]" />
      <span>
        You do not have access to view projects, so this field is unavailable.
        Ask an administrator for project read access to continue.
      </span>
    </p>
  </div>
</template>
