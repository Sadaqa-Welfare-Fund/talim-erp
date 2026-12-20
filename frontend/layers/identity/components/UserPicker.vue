<script setup lang="ts">
/**
 * UserPicker — selects a user from the Identity directory.
 *
 * A cousin of `ContactPartnerPicker` / `ProjectCampaignPicker` with one deliberate
 * inversion: `GET /api/identity/users` has NO server search (only `page`/`pageSize`),
 * so this loads the directory ONCE and filters in the browser, where those two fire
 * a debounced server query per keystroke. The footer discloses the page ceiling so a
 * user beyond it is never silently absent — the same honesty the sibling pickers
 * apply to their own ceiling.
 *
 * The fetch goes through `useIdentityAdmin().listUsers` (a plain call composable,
 * not a page store), so picking a user here cannot mutate Team management's state.
 *
 * Emits the LOCAL `id` — the convention the audit interceptor stamps into
 * `createdBy` — never `externalId`, which is a route key for the team-management
 * detail page, not a reference into business data.
 *
 * The seed goes the other way: `initial` is the `UserRef` the read models embed,
 * so the display name comes from the RECORD, never from a lookup. That asymmetry
 * (write a flat id, read an embedded ref) belongs to the API contract; this
 * control mirrors it rather than hiding it.
 *
 * PERMISSIONS: the directory is `authz.read`, while the forms embedding this control
 * are gated on their own resource's manage key — the two do not imply each other. So
 * the field is gated on holding either authz view key and disabled without them, and
 * the fetch uses the `soft` forbidden policy so a stale-grant 403 toasts instead of
 * navigating to /no-access and destroying the surrounding draft. Team management, which
 * loads the same directory as its PAGE data, keeps the default redirect.
 */
import type { DirectoryUser, UserRef } from '~~/layers/identity/types/access'
import { useIdentityAdmin } from '~~/layers/identity/composables/useIdentityAdmin'
import { AUTHZ_VIEW_PERMISSIONS, BOOTSTRAP_ROLE_KEY } from '~~/layers/identity/constants/authz-permissions'

const userId = defineModel<string | undefined>('userId')

// `initial` is the embedded `{ id, name }` from the record being edited — never a
// bare id. So an inactive manager, or one past the loaded directory page, still
// shows by name instead of degrading to a GUID.
const props = withDefaults(
  defineProps<{
    initial?: UserRef | null
    label?: string
    required?: boolean
    // Set by the consuming form after a failed submit. Drives `.app-invalid`, which
    // is also what a form's scroll-to-first-problem query selects on.
    invalid?: boolean
    /**
     * Drop the visible label, keeping it as the control's accessible name.
     *
     * For a FILTER ROW, where every control is a bare input sitting on one line:
     * the stacked label makes this component taller than its neighbours, so a row
     * mixing it with a plain multi-select lands their inputs at different
     * heights. The forms this was built for all want the label and are unchanged.
     *
     * `label` is still required when this is set — it becomes the `aria-label`.
     * Hiding a name is a layout decision; not having one is an accessibility bug.
     */
    hideLabel?: boolean
  }>(),
  { initial: null, label: 'Manager', required: false, invalid: false, hideLabel: false },
)

// One page covers the whole directory in practice; the footer covers when it does not.
const PAGE_SIZE = 100

// Role chips, mirroring the Team management directory table. The cap is lower
// here (2 vs 3) because a dropdown option is narrower than a table cell.
const ROLE_CHIP_CAP = 2
function roleLabel(key: string): string {
  const s = key.replace(/-/g, ' ')
  return s.charAt(0).toUpperCase() + s.slice(1)
}
function roleTone(key: string): 'primary' | 'neutral' {
  return key === BOOTSTRAP_ROLE_KEY ? 'primary' : 'neutral'
}

const { listUsers } = useIdentityAdmin()

const { hasPermission } = useMyAccess()
const canSearch = computed(() => AUTHZ_VIEW_PERMISSIONS.some((p) => hasPermission(p)))

/**
 * Why the field is dead, said once and shown two ways.
 *
 * <strong>A stacked note costs a second line, which `hideLabel` exists to save.</strong>
 * A form has the room and reads better with the reason in place; a filter row was
 * given `hideLabel` precisely so this control matches the height of the plain
 * inputs beside it, and a note under it puts the difference back — below instead
 * of above. So the same sentence becomes a tooltip there.
 *
 * <strong>Not simply dropped in that case.</strong> On the interaction feed the
 * actor names are already on screen — the server resolves them for anyone holding
 * `srm:interactions.read`, with no directory permission involved — so a disabled
 * box saying only "Unavailable" beside a column of names reads as a broken control
 * rather than a boundary. The reason has to stay reachable.
 */
const unavailableReason
  = 'You do not have access to the people directory, so this field is unavailable.'

// Seeded straight from the record's embedded ref — no request, no id fallback.
// Consuming forms mount only once their record is loaded, so this runs with the
// value already in hand; re-seeding reactively would let a store refresh
// clobber a selection the user had just made.
const selected = ref<{ id: string, displayName: string } | null>(
  props.initial ? { id: props.initial.id, displayName: props.initial.name } : null,
)
const users = ref<DirectoryUser[]>([])
const totalCount = ref(0)
const loading = ref(false)
const loaded = ref(false)

async function ensureLoaded() {
  if (!canSearch.value) return
  if (loaded.value || loading.value) return
  loading.value = true
  try {
    // Never evict the host form over a directory lookup — see the permissions note above.
    const page = await listUsers({ page: 1, pageSize: PAGE_SIZE }, { forbidden: 'soft' })
    users.value = page.items
    totalCount.value = page.totalCount
    loaded.value = true
  }
  catch {
    // useApi already surfaced the error; leave the rest of the form usable.
  }
  finally {
    loading.value = false
  }
}

function matches(u: DirectoryUser, term: string): boolean {
  const t = term.toLowerCase()
  return [u.displayName, u.email, u.username].some((f) => f?.toLowerCase().includes(t))
}

const term = ref('')
const open = ref(false)

// Opening the dropdown loads the directory, once; after that the search text
// is a local filter, so there is nothing to debounce.
watch(open, (isOpen) => {
  if (isOpen) ensureLoaded()
})
const suggestions = computed(() => {
  const t = term.value.trim()
  return t ? users.value.filter((u) => matches(u, t)) : users.value
})

// Emptying the text clears the selection: only a listed person is ever a
// value, and no text is none.
function onInput(event: Event) {
  if (!(event.target as HTMLInputElement).value) selected.value = null
}

// The input menu's model is typed as a list row; a seeded value carries only
// the id and label, which is all the display and the id emit read. Empty is
// passed as `null`, never `undefined`: the combobox underneath treats an
// `undefined` model as uncontrolled and would then ignore a clear made here.
const model = computed({
  get: () => selected.value as DirectoryUser | undefined,
  set: (v) => { selected.value = v ?? null },
})

// The model holds the selected OBJECT; mirror its id outward.
watch(selected, (u) => {
  userId.value = u?.id ?? undefined
})

/**
 * Clear the visible selection when the parent clears the model.
 *
 * NARROW ON PURPOSE — this reacts to the model going EMPTY and never to it
 * taking a value. Seeding from a value is what `initial` does once at mount, and
 * the comment above it explains why doing that reactively would be wrong: a
 * store refresh could clobber a selection the user had just made.
 *
 * Clearing carries none of that risk. There is no value to lose, and a parent
 * setting the model to nothing has said exactly one thing.
 *
 * THE CASE THAT NEEDED IT: a filter row's "clear filters" button resets the
 * store, so `userId` goes undefined while this control still displays the person
 * — the filter is gone from the query and still on screen, which reads as the
 * button not working. Forms never hit it, because they only ever clear by
 * unmounting.
 *
 * No loop: setting `selected` to null fires the watcher above, which writes the
 * `undefined` the model already holds, and Vue does not re-fire on an unchanged
 * value.
 */
watch(userId, (id) => {
  if (id == null && selected.value != null) selected.value = null
})
</script>

<template>
  <div class="flex flex-col gap-1">
    <label v-if="!hideLabel" class="text-xs font-semibold text-surface-700 dark:text-surface-300">
      {{ label }}<span v-if="required"> *</span>
      <span v-else class="font-normal text-surface-400">(optional)</span>
    </label>

    <!-- The tooltip rides this wrapper, never the input menu: the input is
         `disabled` in exactly the case the tooltip explains, and a disabled
         control receives no pointer events, so a tooltip on it would never
         open. With no text (`undefined`) the tooltip is disabled outright. -->
    <UTooltip :text="!canSearch && hideLabel ? unavailableReason : undefined" :content="{ side: 'top' }">
      <span class="block w-full">
      <UInputMenu
        v-model="model"
        v-model:search-term="term"
        v-model:open="open"
        :items="suggestions"
        label-key="displayName"
        :loading="loading"
        :disabled="!canSearch"
        :placeholder="canSearch ? 'Search people…' : 'Unavailable'"
        :aria-label="label"
        ignore-filter
        trailing-icon="i-lucide-chevron-down"
        :color="invalid ? 'error' : undefined"
        :highlight="invalid"
        class="w-full"
        @input="onInput"
      >
        <template #item="{ item }">
          <div class="flex w-full items-center justify-between gap-3 py-0.5">
            <div class="min-w-0">
              <p class="truncate text-[13px] font-medium text-surface-800 dark:text-surface-200">
                {{ item.displayName }}
              </p>
              <p class="truncate text-2xs text-surface-400">{{ item.email || '—' }}</p>
            </div>
  
            <!-- What the person actually does — the tiebreaker between two similar
                 names. Overflow collapses so a long role list cannot widen the row. -->
            <div v-if="item.roles.length" class="flex flex-none items-center gap-1">
              <AppStatusChip
                v-for="key in item.roles.slice(0, ROLE_CHIP_CAP)"
                :key="key"
                :tone="roleTone(key)"
                :label="roleLabel(key)"
              />
              <UTooltip v-if="item.roles.length > ROLE_CHIP_CAP" :text="item.roles.slice(ROLE_CHIP_CAP).map(roleLabel).join(', ')" :content="{ side: 'top' }">
                <span
                  class="text-2xs font-medium text-surface-400"
                >+{{ item.roles.length - ROLE_CHIP_CAP }}</span>
              </UTooltip>
            </div>
          </div>
        </template>
  
        <!-- Reveal the ceiling: N shown of M total, so a user past the loaded page
             is never silently missing. -->
        <template #content-bottom>
          <p
            v-if="totalCount > users.length"
            class="border-t border-surface-100 px-3 py-2 text-2xs text-surface-400 dark:border-surface-700"
          >
            Showing {{ users.length }} of {{ totalCount }}. Type to narrow.
          </p>
        </template>
      </UInputMenu>
      </span>
    </UTooltip>

    <!-- Disabled, not hidden — see the sibling pickers.
         Skipped under `hideLabel`, where the reason is a tooltip instead: the
         wording below assumes a surrounding form, and the second line it costs is
         the one that flag was added to save. -->
    <p v-if="!canSearch && !hideLabel" class="flex items-start gap-1.5 text-2xs text-surface-400">
      <UIcon name="i-lucide-lock" class="mt-0.5 text-[10px]" />
      <span>
        {{ unavailableReason }}
        <template v-if="required">Ask an administrator for directory read access to continue.</template>
        <template v-else>The rest of the form works — this field is simply left empty.</template>
      </span>
    </p>
  </div>
</template>
