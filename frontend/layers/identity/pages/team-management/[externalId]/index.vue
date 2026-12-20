<script setup lang="ts">
import type { DirectoryUser, Role, RoleHistoryEntry } from '~~/layers/identity/types/access'
import { useIdentityAdmin } from '~~/layers/identity/composables/useIdentityAdmin'
import { toggleIn } from '~~/layers/shared/utils/toggleIn'
import { AUTHZ_MANAGE, AUTHZ_VIEW_PERMISSIONS } from '~~/layers/identity/constants/authz-permissions'
import { httpStatusOf } from '~~/layers/shared/utils/httpStatus'
import {
  INACTIVE_ROLES_REASON,
  lifecycleErrorToast,
  lifecycleState,
  type LifecycleAction,
} from '~~/layers/identity/utils/memberLifecycle'

definePageMeta({
  title: 'User access',
  subtitle: 'Assign roles and review access history',
  layout: 'dashboard',
  parent: { to: '/team-management', label: 'Team management' },
  // Manage counts as access — same rule as the directory this drills into.
  middleware: () => {
    const { hasPermission } = useMyAccess()
    if (!AUTHZ_VIEW_PERMISSIONS.some(hasPermission)) return navigateTo('/')
  },
})

const route = useRoute()
const externalId = computed(() => String(route.params.externalId))

const {
  getUserByExternalId, getUserRoles, assignRole, revokeRole, getRoleHistory, listRoles, listPermissions,
  getRolePermissions, computeRoleChanges, deactivateUser, reactivateUser, deleteUser,
} = useIdentityAdmin()
const { hasPermission, externalId: myExternalId } = useMyAccess()
const { formatDateTime, initials } = useAppFormatters()
const toast = useAppToast()
const confirm = useAppConfirm()

const canManage = computed(() => hasPermission(AUTHZ_MANAGE))

// Real name — first + last (not `displayName`, which is the raw externalId GUID
// for not-yet-synced users). Matches the directory listing.
const personName = computed(() =>
  user.value ? [user.value.firstName, user.value.lastName].filter(Boolean).join(' ') : '',
)

// ── Load ─────────────────────────────────────────────────────────────────────
const user = ref<DirectoryUser | null>(null)
const catalog = ref<Role[]>([])
const assigned = ref<Role[]>([]) // resolved roles (id + key) for the current user
const history = ref<RoleHistoryEntry[]>([])
const effectivePermissions = ref<string[]>([]) // union of the assigned roles' permission KEYS
const permDescByKey = ref<Map<string, string | null>>(new Map()) // key → human name (catalog)
const loading = ref(true)

// `desired` is the edited set of role KEYS; `current` is what the user holds now.
const desired = ref<string[]>([])
const current = computed(() => assigned.value.map((r) => r.key))

// The user's effective permissions are the UNION of their assigned roles'
// permission sets (read-only — permissions flow through roles). Refreshed after
// every role save.
async function loadEffectivePermissions(roles: Role[]) {
  const sets = await Promise.all(roles.map((r) => getRolePermissions(r.key).catch(() => [] as string[])))
  effectivePermissions.value = [...new Set(sets.flat())].sort()
}

// ── Effective-permission matrix (read-only) ──────────────────────────────────
// Mirrors the role editor: keys `<module>[:<resource>].<action>` group into cards
// per module (gate + resource × action grid). Here it is READ-ONLY and shows only
// what the user actually holds — a check for granted, a dash otherwise; modules /
// rows with nothing granted are hidden.
const PERM_RE = /^([a-z]+)(?::([a-z]+))?\.([a-z]+)$/
const ACTION_ORDER = ['read', 'manage', 'create', 'update', 'delete']
const MODULE_LEVEL = '(module)'
const MODULE_LABELS: Record<string, string> = { srm: 'SRM', authz: 'Authorization' }
function cap(s: string): string { return s.charAt(0).toUpperCase() + s.slice(1) }
function moduleLabel(m: string): string { return MODULE_LABELS[m] ?? cap(m) }
function rowLabel(r: string): string { return r === MODULE_LEVEL ? 'General' : cap(r) }
function actionLabel(a: string): string { return cap(a) }

interface PermRow { resource: string, cells: { action: string, granted: boolean, exists: boolean }[] }
interface PermCard { module: string, gateGranted: boolean, actions: string[], rows: PermRow[] }

const permissionMatrix = computed<PermCard[]>(() => {
  const granted = new Set(effectivePermissions.value)
  const groups = new Map<string, { gate?: string, actions: Set<string>, rows: Map<string, Record<string, string>> }>()
  for (const key of permDescByKey.value.keys()) {
    const m = PERM_RE.exec(key)
    if (!m) continue
    const [, mod, resource, action] = m
    if (!groups.has(mod!)) groups.set(mod!, { actions: new Set(), rows: new Map() })
    const g = groups.get(mod!)!
    if (!resource && action === 'access') { g.gate = key; continue }
    const rk = resource ?? MODULE_LEVEL
    if (!g.rows.has(rk)) g.rows.set(rk, {})
    g.rows.get(rk)![action!] = key
    g.actions.add(action!)
  }
  const rank = (a: string) => { const i = ACTION_ORDER.indexOf(a); return i === -1 ? ACTION_ORDER.length : i }
  const out: PermCard[] = []
  for (const [module, g] of groups) {
    const actions = [...g.actions].sort((a, b) => rank(a) - rank(b) || a.localeCompare(b))
    const rows: PermRow[] = [...g.rows.entries()]
      .sort(([a], [b]) => (a === MODULE_LEVEL ? -1 : b === MODULE_LEVEL ? 1 : a.localeCompare(b)))
      .map(([resource, byAction]) => ({
        resource,
        cells: actions.map((a) => ({ action: a, exists: !!byAction[a], granted: !!byAction[a] && granted.has(byAction[a]!) })),
      }))
      .filter((r) => r.cells.some((c) => c.granted))
    const gateGranted = !!g.gate && granted.has(g.gate)
    if (rows.length || gateGranted) out.push({ module, gateGranted, actions, rows })
  }
  return out
})

/**
 * `spinner: false` refetches behind the current view. The page spinner replaces the whole section, which remounts
 * the tabs and drops the admin back on "Roles"; after a lifecycle action the stale view is locked by `pending`
 * until the fresh data lands, so there is nothing to hide.
 */
async function load({ spinner = true }: { spinner?: boolean } = {}) {
  if (spinner) loading.value = true
  try {
    // The single-user fetch is by externalId; role ops need the LOCAL id from it.
    // The permission catalog gives each key its human name (description).
    const [u, cat, perms] = await Promise.all([getUserByExternalId(externalId.value), listRoles(), listPermissions()])
    user.value = u
    catalog.value = cat
    permDescByKey.value = new Map(perms.map((p) => [p.key, p.description]))
    const [roles, hist] = await Promise.all([getUserRoles(u.id), getRoleHistory(u.id)])
    assigned.value = roles
    history.value = hist
    desired.value = roles.map((r) => r.key)
    await loadEffectivePermissions(roles)
  }
  catch {
    user.value = null
  }
  finally {
    loading.value = false
  }
}
onMounted(() => load())

// ── Self-lockout ─────────────────────────────────────────────────────────────
// Without the role→permissions catalog (Phase 2) the UI cannot tell which role
// carries `authz.manage`, so when editing YOURSELF it conservatively locks the
// removal of any role you currently hold — you can add, not strip your own access.
const isSelf = computed(() => !!user.value && !!myExternalId.value && user.value.externalId === myExternalId.value)

// Provisioning is two steps and this user is stuck between them. Gated on
// `!loading` because `assigned` is fetched separately from `user` — without it
// every user would flash the warning while that call is in flight. Suppressed for
// an inactive user: they cannot sign in at all, so a missing role is moot and the
// notice would only bury the fact that actually matters.
const needsRole = computed(
  () => !loading.value && !!user.value && user.value.isActive && !assigned.value.length,
)
function isRemovalLocked(role: Role): boolean {
  return isSelf.value && current.value.includes(role.key)
}
/** Why a role checkbox is disabled, or null. An inactive member gets no roles (the server answers 409). */
function checkboxReason(role: Role): string | null {
  if (!user.value?.isActive) return INACTIVE_ROLES_REASON
  if (isRemovalLocked(role)) return "You can't remove your own role."
  return null
}

// ── Save ─────────────────────────────────────────────────────────────────────
const changes = computed(() => computeRoleChanges(current.value, desired.value))
const dirty = computed(() => changes.value.assign.length > 0 || changes.value.revoke.length > 0)
const saving = ref(false)

async function onSave() {
  if (!user.value || !canManage.value || !dirty.value || saving.value || pending.value) return
  const id = user.value.id
  const roleIdByKey = new Map(assigned.value.map((r) => [r.key, r.id]))
  saving.value = true
  try {
    for (const key of changes.value.assign) await assignRole(id, key)
    for (const key of changes.value.revoke) {
      const roleId = roleIdByKey.get(key)
      if (roleId) await revokeRole(id, roleId)
    }
    // Re-sync from the server (authoritative ids + fresh history).
    const [roles, hist] = await Promise.all([getUserRoles(id), getRoleHistory(id)])
    assigned.value = roles
    history.value = hist
    desired.value = roles.map((r) => r.key)
    await loadEffectivePermissions(roles)
    toast.success('Access updated', personName.value || user.value.email || undefined)
  }
  finally {
    saving.value = false
  }
}

// ── Lifecycle (deactivate / reactivate / delete) ─────────────────────────────
const lifecycle = computed(() =>
  lifecycleState({ canManage: canManage.value, isSelf: isSelf.value, isActive: !!user.value?.isActive }),
)
/** The action in flight. One lock for the lifecycle buttons AND role Save, so the two never interleave. */
const pending = ref<LifecycleAction | null>(null)
const memberName = computed(() => personName.value || user.value?.email || 'This member')

const LIFECYCLE_BUTTONS: Record<LifecycleAction, { label: string, icon: string, color: 'neutral' | 'error' }> = {
  deactivate: { label: 'Deactivate', icon: 'i-lucide-user-x', color: 'neutral' },
  reactivate: { label: 'Reactivate', icon: 'i-lucide-user-check', color: 'neutral' },
  delete: { label: 'Delete', icon: 'i-lucide-trash-2', color: 'error' },
}

const REJECT = { rejectLabel: 'Cancel', rejectProps: { severity: 'secondary', text: true } }

function onLifecycle(action: LifecycleAction) {
  if (!user.value || lifecycle.value.disabledReason || pending.value || saving.value) return
  const name = memberName.value
  // `accept` RETURNS the promise: the dialog awaits it, so it stays open and busy until the call settles.
  if (action === 'deactivate') {
    confirm.require({
      header: `Deactivate ${name}?`,
      message: `${name} is signed out and loses access immediately. All roles will be removed. `
        + 'You can reactivate later, but roles must be reassigned.',
      acceptLabel: 'Deactivate',
      acceptProps: { severity: 'warn' },
      ...REJECT,
      accept: () => runAction('deactivate'),
    })
  }
  else if (action === 'delete') {
    confirm.require({
      header: `Delete ${name}?`,
      message: `${name} will be removed from sign-in and from the team. Their past activity stays. `
        + "This can't be undone.",
      acceptLabel: 'Delete member',
      acceptProps: { severity: 'danger' },
      ...REJECT,
      accept: () => runAction('delete'),
    })
  }
  else {
    // Benign and reversible: no confirm.
    void runAction('reactivate')
  }
}

async function runAction(action: LifecycleAction) {
  if (!user.value || pending.value) return
  const id = user.value.id // LOCAL id
  const name = memberName.value
  pending.value = action
  try {
    if (action === 'delete') {
      await deleteUser(id)
      toast.success('Member deleted', name)
      await navigateTo('/team-management', { replace: true })
      return
    }
    if (action === 'deactivate') {
      await deactivateUser(id)
      toast.success('Member deactivated', name)
    }
    else {
      await reactivateUser(id)
      toast.success('Member reactivated', 'Assign roles to restore their access.')
    }
    // Full refetch: deactivate revoked every role on the server, so `desired` must not keep the old ones.
    await load({ spinner: false })
  }
  catch (err) {
    if (httpStatusOf(err) === 404) {
      await navigateTo('/team-management', { replace: true })
      return
    }
    // The server changed nothing; the page stays as it was.
    const { summary, detail } = lifecycleErrorToast(action, name, err)
    toast.error(summary, detail)
  }
  finally {
    pending.value = null
  }
}

// ── History → actor label ─────────────────────────────────────────────────────
function actorLabel(e: RoleHistoryEntry): string {
  if (!e.actorUserId) return 'System'
  if (user.value && e.actorUserId === user.value.id) return `${user.value.displayName} (themselves)`
  return `${e.actorUserId.slice(0, 8)}…` // no lookup-by-local-id endpoint (Phase 1 limit)
}

// `slot` names the template that renders each tab's panel.
const tabs = computed(() => [
  { label: 'Roles', value: 'access', slot: 'access' as const },
  { label: 'Permissions', value: 'permissions', slot: 'permissions' as const },
  { label: 'History', value: 'history', slot: 'history' as const },
])
</script>

<template>
  <section class="space-y-5">
    <div v-if="loading" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <AppEmptyState
      v-else-if="!user"
      icon="i-lucide-triangle-alert"
      title="User not found"
      subtitle="This user could not be loaded. They may not be in the directory."
    />

    <template v-else>
      <!-- Header -->
      <div class="flex flex-wrap items-center gap-4 border border-surface-200 bg-surface-0 p-4 dark:border-surface-700 dark:bg-surface-800">
        <div class="flex h-12 w-12 shrink-0 items-center justify-center bg-primary-500/10 text-sm font-bold text-primary-600 dark:text-primary-400">
          {{ personName ? initials(personName) : '—' }}
        </div>
        <div class="min-w-0 flex-1">
          <h2 class="truncate text-lg font-bold text-surface-900 dark:text-surface-50">{{ personName || '—' }}</h2>
          <p class="truncate text-[13px] text-surface-500 dark:text-surface-400">{{ user.email || '—' }}</p>
        </div>
        <AppStatusChip :tone="user.isActive ? 'success' : 'neutral'" :label="user.isActive ? 'Active' : 'Inactive'" />
        <div v-if="lifecycle.visible.length" class="flex items-center gap-2">
          <AppDisabledReason v-for="action in lifecycle.visible" :key="action" :reason="lifecycle.disabledReason">
            <UButton
              size="sm"
              variant="outline"
              :color="LIFECYCLE_BUTTONS[action].color"
              :icon="LIFECYCLE_BUTTONS[action].icon"
              :label="LIFECYCLE_BUTTONS[action].label"
              :disabled="!!lifecycle.disabledReason || !!pending || saving"
              :loading="pending === action"
              @click="onLifecycle(action)"
            />
          </AppDisabledReason>
        </div>
      </div>

      <!-- Above the tabs, not inside one: the gap is about the person, so it must
           hold from Roles, Permissions and History alike — and inside the Roles
           tab it would only restate the toggles the admin is already looking at. -->
      <!-- role/aria-live/aria-atomic: the live-region semantics PrimeVue's Message
           carried; UAlert renders none, so without them a screen reader never
           announces this. -->
      <UAlert
        v-if="needsRole"
        color="warning"
        variant="subtle"
        role="alert"
        aria-live="assertive"
        aria-atomic="true"
      >
        <template #description>
          <p class="font-semibold">No access yet</p>
          <p class="mt-0.5 text-[13px]">
            {{ personName || 'This person' }} can sign in, but every module stays hidden
            until a role is assigned. Assign one in the Roles tab below.
          </p>
        </template>
      </UAlert>

      <UTabs :items="tabs" default-value="access" variant="link" :unmount-on-hide="true">
        <!-- Roles -->
        <template #access>
          <div class="mb-3 flex items-start justify-between gap-4">
            <p class="text-[13px] text-surface-500 dark:text-surface-400">
              Roles bundle permissions. Assigning a role grants everything it carries.
            </p>
            <UButton
              v-if="canManage"
              label="Save Changes"
              icon="i-lucide-check"
              :disabled="!dirty || !!pending"
              :loading="saving"
              @click="onSave"
            />
          </div>

          <UAlert
            v-if="isSelf"
            color="warning"
            variant="subtle"
            role="alert"
            aria-live="assertive"
            aria-atomic="true"
            description="You can't remove your own roles. This prevents locking yourself out. Another admin can."
            class="mb-4"
          />

          <div class="border border-surface-200 bg-surface-0 dark:border-surface-700 dark:bg-surface-800">
            <div v-if="!catalog.length" class="px-4 py-6 text-center text-[13px] text-surface-400">
              No roles in the catalog yet.
            </div>
            <div
              v-for="role in catalog"
              :key="role.id"
              class="flex items-center justify-between gap-4 border-b border-surface-100 px-4 py-3 last:border-b-0 dark:border-surface-700"
            >
              <div class="min-w-0">
                <p class="text-[13px] font-medium text-surface-900 dark:text-surface-100">{{ role.key }}</p>
                <p class="truncate text-2xs text-surface-400">{{ role.description || '—' }}</p>
              </div>
              <AppDisabledReason :reason="checkboxReason(role)">
                <UCheckbox
                  :model-value="desired.includes(role.key)"
                  :disabled="!canManage || !user.isActive || isRemovalLocked(role)"
                  :aria-label="role.key"
                  @update:model-value="desired = toggleIn(desired, role.key, $event)"
                />
              </AppDisabledReason>
            </div>
          </div>
        </template>

        <!-- Permissions (read-only, derived from the assigned roles) -->
        <template #permissions>
          <p class="mb-3 text-[13px] text-surface-500 dark:text-surface-400">
            Effective permissions: everything the assigned roles grant. Read-only; change them by changing roles.
          </p>
          <AppEmptyState
            v-if="!effectivePermissions.length"
            compact
            icon="i-lucide-key"
            title="No permissions"
            subtitle="This user's roles grant no permissions yet."
          />
          <div v-else class="grid grid-cols-1 gap-4 lg:grid-cols-2">
            <div
              v-for="card in permissionMatrix"
              :key="card.module"
              class="overflow-hidden border border-surface-200 dark:border-surface-700"
            >
              <div class="flex items-center justify-between gap-3 border-b border-surface-100 bg-surface-50 px-4 py-2.5 dark:border-surface-700 dark:bg-surface-800/50">
                <span class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">{{ moduleLabel(card.module) }}</span>
                <span
                  v-if="card.gateGranted"
                  class="inline-flex items-center gap-1 bg-primary-50 px-2 py-0.5 text-2xs font-medium text-primary-700 dark:bg-primary-950/40 dark:text-primary-300"
                >
                  <UIcon name="i-lucide-check" class="text-[9px]" /> Access
                </span>
              </div>

              <table class="w-full text-[13px]">
                <thead>
                  <tr class="border-b border-surface-100 text-surface-400 dark:border-surface-700">
                    <th class="px-4 py-1.5 text-left font-medium">Resource</th>
                    <th v-for="a in card.actions" :key="a" class="px-3 py-1.5 text-center font-medium">{{ actionLabel(a) }}</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="row in card.rows" :key="row.resource" class="border-b border-surface-100 last:border-b-0 dark:border-surface-700">
                    <td class="px-4 py-2 font-medium text-surface-800 dark:text-surface-200">{{ rowLabel(row.resource) }}</td>
                    <td v-for="c in row.cells" :key="c.action" class="px-3 py-2 text-center">
                      <UIcon v-if="c.granted" name="i-lucide-check" class="text-xs text-primary-500" />
                      <span v-else class="text-surface-300 dark:text-surface-600">—</span>
                    </td>
                  </tr>
                </tbody>
              </table>
            </div>
          </div>
        </template>

        <!-- History -->
        <template #history>
          <AppEmptyState
            v-if="!history.length"
            compact
            icon="i-lucide-history"
            title="No history yet"
            subtitle="Role grants and revocations will appear here."
          />
          <div v-else class="border border-surface-200 bg-surface-0 p-4 dark:border-surface-700 dark:bg-surface-800">
            <ol class="space-y-4">
              <li v-for="(e, i) in history" :key="i" class="flex items-baseline justify-between gap-3">
                <div class="min-w-0">
                  <span
                    class="mr-2 px-1.5 py-0.5 text-2xs font-semibold uppercase tracking-wide"
                    :class="e.action === 'assigned'
                      ? 'bg-primary-50 text-primary-700 dark:bg-primary-950/40 dark:text-primary-300'
                      : 'bg-rose-50 text-rose-700 dark:bg-rose-950/40 dark:text-rose-300'"
                  >{{ e.action }}</span>
                  <span class="text-[13px] font-medium text-surface-800 dark:text-surface-200">{{ e.roleKey }}</span>
                  <span class="ml-2 text-2xs text-surface-400">by {{ actorLabel(e) }}</span>
                </div>
                <span class="shrink-0 text-2xs tabular-nums text-surface-400">{{ formatDateTime(e.occurredUtc) }}</span>
              </li>
            </ol>
          </div>
        </template>
      </UTabs>
    </template>
  </section>
</template>
