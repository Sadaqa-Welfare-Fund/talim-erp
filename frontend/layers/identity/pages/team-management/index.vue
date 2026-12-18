<script setup lang="ts">
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import type { DirectoryUser } from '~~/layers/identity/types/access'
import { useIdentityAdmin } from '~~/layers/identity/composables/useIdentityAdmin'
import { AUTHZ_MANAGE, AUTHZ_VIEW_PERMISSIONS, BOOTSTRAP_ROLE_KEY } from '~~/layers/identity/constants/authz-permissions'
import type { AppDataTableColumn } from '~~/layers/shared/components/AppDataTable.vue'

definePageMeta({
  title: 'Team management',
  subtitle: 'Manage users, roles, and access',
  layout: 'dashboard',
  // Manage counts as access: an administrator who may assign roles may see the
  // directory, whether or not the read key was granted separately.
  middleware: () => {
    const { hasPermission } = useMyAccess()
    if (!AUTHZ_VIEW_PERMISSIONS.some(hasPermission)) return navigateTo('/')
  },
})

const { listUsers, listRoles, syncUsers, createUser } = useIdentityAdmin()
const { hasPermission } = useMyAccess()
const { formatDate, initials } = useAppFormatters()

// The person's real name — first + last. `displayName` is skipped because the
// backend fills it with the raw externalId (a GUID) for not-yet-synced users.
function fullName(u: DirectoryUser): string {
  return [u.firstName, u.lastName].filter(Boolean).join(' ')
}

// Role chips: humanise the kebab key (`partner-manager` → "Partner manager"),
// accent the bootstrap admin, and cap the visible count so the cell never sprawls.
// Unfinished provisioning is flagged on the row's own leading edge (main.css
// `tr.app-row-flag`), so the column reads vertically; it reinforces the
// "Needs a role" label, never carries the meaning alone.
function flagRow(u: DirectoryUser): string | undefined {
  return u.roles.length ? undefined : 'app-row-flag'
}

const ROLE_CHIP_CAP = 3
function roleLabel(key: string): string {
  const s = key.replace(/-/g, ' ')
  return s.charAt(0).toUpperCase() + s.slice(1)
}
function roleTone(key: string): 'primary' | 'neutral' {
  return key === BOOTSTRAP_ROLE_KEY ? 'primary' : 'neutral'
}
const toast = useAppToast()

const canManage = computed(() => hasPermission(AUTHZ_MANAGE))

// ── Directory (server-paginated + server filters) ────────────────────────────
const items = ref<DirectoryUser[]>([])
const loading = ref(false)
const page = ref(1)
const pageSize = ref(20)
const totalCount = ref(0)

// Filters (all server-side).
const search = ref('')
const role = ref<string | null>(null)
const includeInactive = ref(false)
const hasActiveFilters = computed(() => !!search.value.trim() || !!role.value || includeInactive.value)

/**
 * A read that fails must not read as a directory that is empty.
 *
 * Without this the table falls to its `#empty` slot and offers to run a sync —
 * an action for a problem the reader does not have, after a request that simply
 * did not return.
 *
 * NOT the rule for the writes below, and the difference is where it leaves the
 * user: a rejected create keeps its dialog and its draft, so they are looking at
 * what they typed. A rejected read leaves them looking at a claim.
 */
const failed = ref(false)

async function load() {
  loading.value = true
  failed.value = false
  try {
    const res = await listUsers({
      page: page.value,
      pageSize: pageSize.value,
      search: search.value,
      role: role.value ?? undefined,
      includeInactive: includeInactive.value,
    })
    items.value = res.items
    totalCount.value = res.totalCount
  }
  catch {
    // useApi already surfaced the server's reason; this only stops the empty
    // state from claiming the directory is empty.
    failed.value = true
    items.value = []
    totalCount.value = 0
  }
  finally {
    loading.value = false
  }
}
onMounted(load)

// A filter change always returns to page 1.
function applyFilters() {
  page.value = 1
  load()
}
function resetFilters() {
  search.value = ''
  role.value = null
  includeInactive.value = false
  applyFilters()
}

function onPage(e: { page: number, rows: number }) {
  page.value = e.page + 1
  pageSize.value = e.rows
  load()
}

// Debounced search → server.
let searchTimer: ReturnType<typeof setTimeout> | undefined
function onSearch(value: string) {
  search.value = value
  clearTimeout(searchTimer)
  searchTimer = setTimeout(applyFilters, 300)
}
onBeforeUnmount(() => clearTimeout(searchTimer))

// Role filter options from the catalog (single role, backend `role` param).
const roleOptions = ref<{ label: string, value: string }[]>([])
onMounted(async () => {
  roleOptions.value = (await listRoles()).map((r) => ({ label: roleLabel(r.key), value: r.key }))
})

// ── New user ─────────────────────────────────────────────────────────────────
// Mirrors the New role dialog in `system-settings/roles/index.vue`: inline Dialog, a
// validity computed driving `:disabled`, no catch (useApi toasts the server's
// reason). The 409 is the exception — a duplicate email is the ROUTINE failure
// here, and a toast fades while the admin is still looking at the field to fix.
const showCreate = ref(false)
const creating = ref(false)
const createError = ref('')
const newUser = reactive({ email: '', displayName: '' })

// Mirrors CreateUserCommandValidator so an unwinnable round trip is not made.
const EMAIL_MAX = 255
const DISPLAY_NAME_MAX = 200
const emailValid = computed(() => {
  const v = newUser.email.trim()
  return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(v) && v.length <= EMAIL_MAX
})
const displayNameValid = computed(() => {
  const v = newUser.displayName.trim()
  return !!v && v.length <= DISPLAY_NAME_MAX
})
const canCreate = computed(() => emailValid.value && displayNameValid.value)

function clearCreateError() {
  createError.value = ''
}

function openCreate() {
  newUser.email = ''
  newUser.displayName = ''
  createError.value = ''
  showCreate.value = true
}

async function submitCreate() {
  if (!canCreate.value || creating.value) return
  creating.value = true
  createError.value = ''
  try {
    const user = await createUser(newUser.email.trim(), newUser.displayName.trim())
    showCreate.value = false
    toast.success('User created', `${user.displayName} has no access yet. Assign roles below.`)
    // Created users come back with `roles: []`, so lead straight into step 2.
    // The route is keyed by externalId; the local id drives the role calls there.
    navigateTo(`/team-management/${user.externalId}`)
  }
  catch (err) {
    // Keep the dialog open with the entered values so the email can be corrected.
    const status = (err as { statusCode?: number, response?: { status?: number } })
    if ((status?.statusCode ?? status?.response?.status) === 409)
      createError.value = 'A user with this email already exists.'
  }
  finally {
    creating.value = false
  }
}

// ── Sync ─────────────────────────────────────────────────────────────────────
const syncing = ref(false)
async function onSync() {
  if (syncing.value) return
  syncing.value = true
  try {
    await syncUsers()
    toast.success('Sync started', 'The directory will update shortly. Reload to see new users.')
  }
  finally {
    syncing.value = false
  }
}

const columns: AppDataTableColumn[] = [
  { key: 'person', header: 'Person' },
  { key: 'status', header: 'Status' },
  { key: 'last-synced', header: 'Last synced' },
  { key: 'actions', class: 'w-12' },
]
</script>

<template>
  <section class="space-y-5">
    <div class="flex flex-wrap items-center justify-between gap-3">
      <p class="text-[13px] text-surface-500 dark:text-surface-400">
        {{ totalCount }} {{ totalCount === 1 ? 'user' : 'users' }}
        <span class="text-surface-400">· synced from the directory</span>
      </p>
      <div v-if="canManage" class="flex items-center gap-2">
        <UButton
          label="New User"
          icon="i-lucide-user-plus"
          @click="openCreate"
        />
        <UButton
          color="neutral"
          variant="outline"
          label="Sync"
          icon="i-lucide-refresh-cw"
          :loading="syncing"
          @click="onSync"
        />
      </div>
    </div>

    <AppCard flush>
      <AppFilterBar
        :search="search"
        search-placeholder="Search name, email…"
        :has-active-filters="hasActiveFilters"
        @update:search="onSearch"
        @reset="resetFilters"
      >
        <USelectMenu
          v-model="role"
          :items="roleOptions"
          label-key="label"
          value-key="value"
          placeholder="Role"
          size="sm"
          clear
          class="w-52"
          @update:model-value="applyFilters"
        />
        <div class="flex items-center gap-2">
          <label for="include-inactive" class="text-xs text-surface-500 dark:text-surface-400">Include inactive</label>
          <USwitch id="include-inactive" v-model="includeInactive" @update:model-value="applyFilters" />
        </div>
      </AppFilterBar>

      <AppDataTable
        :value="items"
        :loading="loading"
        lazy
        :paginator="totalCount > 10"
        :total-records="totalCount"
        :rows="pageSize"
        :rows-per-page-options="[10, 20, 50]"
        data-key="id"
        :row-class="flagRow"
        variant="flush" :columns="columns"
        @page="onPage"
      >
        <template #empty>
          <!-- Three different sentences, because they are three different
               facts: the request failed, the filters excluded everyone, or the
               directory really is empty. -->
          <AppFailedState
            v-if="!loading && failed"
            compact
            title="The directory could not be loaded"
            subtitle="The request did not complete, so the directory is not known to be empty. Try again."
            @retry="load()"
          />
          <AppEmptyState
            v-else-if="!loading && hasActiveFilters"
            compact
            icon="i-lucide-search"
            title="No users match these filters"
            subtitle="Try a different search, role, or clear the filters."
          >
            <template #action>
              <UButton color="neutral" variant="outline" label="Clear Filters" icon="i-lucide-funnel-x" @click="resetFilters" />
            </template>
          </AppEmptyState>
          <AppEmptyState
            v-else-if="!loading"
            compact
            icon="i-lucide-users"
            title="No users yet"
            subtitle="The directory is empty until the first sync populates it."
          >
            <template v-if="canManage" #action>
              <UButton color="neutral" variant="outline" label="Sync Now" icon="i-lucide-refresh-cw" :loading="syncing" @click="onSync" />
            </template>
          </AppEmptyState>
        </template>

        <template #person-cell="{ row: data }: { row: DirectoryUser }">
            <NuxtLink :to="`/team-management/${data.externalId}`" class="flex items-center gap-2.5">
              <div class="flex h-7 w-7 shrink-0 items-center justify-center bg-primary-500/10 text-2xs font-bold text-primary-600 dark:text-primary-400">
                {{ fullName(data) ? initials(fullName(data)) : '—' }}
              </div>
              <div class="min-w-0">
                <p class="truncate text-[13px] font-semibold text-primary-600 hover:underline dark:text-primary-400">{{ fullName(data) || '—' }}</p>
                <p class="truncate text-2xs text-surface-400">{{ data.email || '—' }}</p>
                <div v-if="data.roles.length" class="mt-1 flex flex-wrap items-center gap-1">
                  <AppStatusChip
                    v-for="key in data.roles.slice(0, ROLE_CHIP_CAP)"
                    :key="key"
                    :tone="roleTone(key)"
                    :label="roleLabel(key)"
                  />
                  <UTooltip v-if="data.roles.length > ROLE_CHIP_CAP" :text="data.roles.slice(ROLE_CHIP_CAP).map(roleLabel).join(', ')" :content="{ side: 'top' }">
                    <span
                      class="text-2xs font-medium text-surface-400"
                    >+{{ data.roles.length - ROLE_CHIP_CAP }}</span>
                  </UTooltip>
                </div>
                <!-- Same slot the chips occupy, so row height never jumps. -->
                <p v-else class="mt-1 flex items-center gap-1 text-2xs font-medium text-warning">
                  <UIcon name="i-lucide-triangle-alert" class="text-[10px]" />
                  Needs a role
                </p>
              </div>
            </NuxtLink>
          </template>

        <template #status-cell="{ row: data }: { row: DirectoryUser }">
            <AppStatusChip :tone="data.isActive ? 'success' : 'neutral'" :label="data.isActive ? 'Active' : 'Inactive'" />
          </template>

        <template #last-synced-cell="{ row: data }: { row: DirectoryUser }">
            <span class="flex items-center gap-1.5 whitespace-nowrap text-[13px] text-surface-500 tabular-nums dark:text-surface-400">
              <UIcon name="i-lucide-calendar" class="text-xs text-surface-400" />
              {{ formatDate(data.lastSyncedUtc) }}
            </span>
          </template>

        <template #actions-cell>
            <UIcon name="i-lucide-chevron-right" class="text-xs text-surface-400" />
          </template>
      </AppDataTable>
    </AppCard>

    <UModal
      v-model:open="showCreate"
      title="New user"
      :close="!creating"
      :dismissible="!creating"
      class="sm:max-w-[32rem]"
      :content="keepOpenOnOutsideClick"
    >
      <template #body>
        <!-- role/aria-live/aria-atomic: the live-region semantics PrimeVue's Message
             carried; UAlert renders none, so without them a screen reader never
             announces this. -->
        <UAlert
          v-if="createError"
          color="error"
          variant="subtle"
          role="alert"
          aria-live="assertive"
          aria-atomic="true"
          :description="createError"
          close
          class="mb-4"
          @update:open="(open) => !open && clearCreateError()"
        />

        <div class="flex flex-col gap-4">
          <div class="flex flex-col gap-1">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Email *</label>
            <UInput
              v-model="newUser.email"
              type="email"
              placeholder="ayse.yilmaz@org.au"
              :disabled="creating"
              :color="(!!newUser.email.trim() && !emailValid) ? 'error' : undefined"
              :highlight="!!newUser.email.trim() && !emailValid"
              autofocus
            />
            <small class="text-surface-400">
              Also becomes the username. No password is set and no invitation email is
              sent. The person signs in with their organisation account.
            </small>
          </div>

          <div class="flex flex-col gap-1">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Display name *</label>
            <UInput
              v-model="newUser.displayName"
              placeholder="Ayşe Yılmaz"
              :disabled="creating"
              :color="(!!newUser.displayName.trim() && !displayNameValid) ? 'error' : undefined"
              :highlight="!!newUser.displayName.trim() && !displayNameValid"
            />
            <small class="text-surface-400">
              Split at the first space into first and last name. "Fatima Zahra Al-Amin"
              becomes Fatima / Zahra Al-Amin.
            </small>
          </div>
        </div>
      </template>
      <template #footer>
        <UButton color="neutral" variant="ghost" label="Cancel" :disabled="creating" @click="showCreate = false" />
        <UButton label="Create User" icon="i-lucide-check" :disabled="!canCreate" :loading="creating" @click="submitCreate" />
      </template>
    </UModal>
  </section>
</template>
