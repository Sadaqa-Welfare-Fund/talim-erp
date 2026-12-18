<script setup lang="ts">
import type { Role, Permission } from '~~/layers/identity/types/access'
import { useIdentityAdmin } from '~~/layers/identity/composables/useIdentityAdmin'
import { toggleIn } from '~~/layers/shared/utils/toggleIn'
import { systemSettingsTabGuard } from '~~/layers/identity/composables/useSystemSettingsTabs'
import { AUTHZ_MANAGE, BOOTSTRAP_ROLE_KEY } from '~~/layers/identity/constants/authz-permissions'
import {
  closePermissions,
  dependentsOf,
  missingImplications,
} from '~~/layers/identity/constants/permission-implications'

/**
 * A drill-down BELOW the Roles tab, which is why it carries no tab strip: the
 * breadcrumb already says where it sits, and a strip here would offer to switch
 * tabs from inside a record that belongs to one of them.
 *
 * `parent` is the tab, not `/system-settings` — that route only redirects, so
 * pointing at it would send the back link through the landing rule to arrive
 * where it could have gone directly.
 */
definePageMeta({
  title: 'Role',
  subtitle: 'Edit the role and the permissions it grants',
  layout: 'dashboard',
  parent: { to: '/system-settings/roles', label: 'System Settings' },
  middleware: systemSettingsTabGuard('roles'),
})

const route = useRoute()
const roleKey = computed(() => String(route.params.key))

const { listRoles, listPermissions, getRolePermissions, updateRole, setRolePermissions, deleteRole } = useIdentityAdmin()
const { hasPermission, roles: myRoles } = useMyAccess()
const confirm = useAppConfirm()
const toast = useAppToast()

const canManage = computed(() => hasPermission(AUTHZ_MANAGE))

const role = ref<Role | null>(null)
const catalog = ref<Permission[]>([])
const loading = ref(true)

// Editable state + baselines for dirty tracking.
const description = ref('')
const selected = ref<string[]>([]) // permission keys
let baseDescription = ''
let baseSelected: string[] = []

/**
 * What the stored role was missing to be legal, when it was missing anything.
 *
 * Drives the note above the matrix. A page that opens with unsaved changes and
 * no explanation is indistinguishable from a defect, and this one opens dirty
 * on purpose whenever a role predates the implications.
 */
const corrected = ref<string[]>([])

/** Every key the catalogue publishes. The closure will not invent one. */
const catalogKeys = computed(() => catalog.value.map((p) => p.key))

async function load() {
  loading.value = true
  try {
    const [roles, perms, current] = await Promise.all([listRoles(), listPermissions(), getRolePermissions(roleKey.value)])
    role.value = roles.find((r) => r.key === roleKey.value) ?? null
    catalog.value = perms
    description.value = role.value?.description ?? ''

    // The stored set may predate the implications, and the backend has never
    // enforced them. Show the CORRECTED set and leave the page dirty against
    // what the server actually holds: seeding the baseline with the correction
    // would make the page look clean and leave a role nobody edits broken
    // forever, and showing the stored set unchanged would let an administrator
    // edit something unrelated, save, and grant permissions they never chose.
    corrected.value = missingImplications(current, catalogKeys.value)
    selected.value = closePermissions(current, catalogKeys.value)
    baseDescription = description.value
    baseSelected = [...current].sort()
  }
  catch {
    role.value = null
  }
  finally {
    loading.value = false
  }
}
onMounted(load)

// ── Permission model, built from the catalog keys ────────────────────────────
// Keys follow `<module>[:<resource>].<action>`. Grouped into a card PER MODULE:
//   `<module>.access`            → the module GATE (a toggle atop the card)
//   `<module>:<resource>.<action>` → a resource row × action columns
//   `<module>.<action>`          → a module-level row (no resource, e.g. authz)
// This is data-driven — every module renders the same card, no `srm:` hardcoding.
interface ModuleGroup {
  module: string
  gate?: string // the `.access` permission key
  actions: string[] // ordered column actions (excludes `access`)
  rows: { resource: string, byAction: Record<string, string> }[]
}

const PERM_RE = /^([a-z]+)(?::([a-z]+))?\.([a-z]+)$/
const ACTION_ORDER = ['read', 'manage', 'create', 'update', 'delete']
const MODULE_LEVEL = '(module)' // synthetic resource id for module-level rows

function actionRank(a: string): number {
  const i = ACTION_ORDER.indexOf(a)
  return i === -1 ? ACTION_ORDER.length : i
}

const moduleGroups = computed<ModuleGroup[]>(() => {
  const groups = new Map<string, {
    gate?: string
    actions: Set<string>
    rows: Map<string, Record<string, string>>
  }>()
  for (const p of catalog.value) {
    const m = PERM_RE.exec(p.key)
    if (!m) continue
    const [, mod, resource, action] = m
    if (!groups.has(mod!)) groups.set(mod!, { actions: new Set(), rows: new Map() })
    const g = groups.get(mod!)!
    // `<module>.access` (no resource) is the module gate, not a matrix cell.
    if (!resource && action === 'access') { g.gate = p.key; continue }
    const rowKey = resource ?? MODULE_LEVEL
    if (!g.rows.has(rowKey)) g.rows.set(rowKey, {})
    g.rows.get(rowKey)![action!] = p.key
    g.actions.add(action!)
  }
  return [...groups.entries()].map(([module, g]) => ({
    module,
    gate: g.gate,
    actions: [...g.actions].sort((a, b) => actionRank(a) - actionRank(b) || a.localeCompare(b)),
    rows: [...g.rows.entries()]
      .sort(([a], [b]) => (a === MODULE_LEVEL ? -1 : b === MODULE_LEVEL ? 1 : a.localeCompare(b)))
      .map(([resource, byAction]) => ({ resource, byAction })),
  }))
})

// Human names for each permission key, from the catalog's `description`.
const descByKey = computed(() => new Map(catalog.value.map((p) => [p.key, p.description])))

const MODULE_LABELS: Record<string, string> = { srm: 'SRM', authz: 'Authorization' }
function moduleLabel(m: string): string {
  return MODULE_LABELS[m] ?? m.charAt(0).toUpperCase() + m.slice(1)
}
function cap(s: string): string {
  return s.charAt(0).toUpperCase() + s.slice(1)
}
function rowLabel(resource: string): string {
  return resource === MODULE_LEVEL ? 'General' : cap(resource)
}
function actionLabel(a: string): string {
  return cap(a)
}

// ── The implications, applied as the boxes are clicked ───────────────────────
/**
 * One handler for every checkbox, including the gate.
 *
 * `setChecked` hands it the array the tick would leave; this decides whether the key
 * was added or removed and closes the set in the matching direction. Nothing is
 * disabled: a checkbox that refuses to move reads as a defect before it reads
 * as a rule, and it makes the administrator work out an ordering the
 * application already knows.
 *
 * Nothing is silently undone either. Whatever this leaves on screen is exactly
 * what a save would send.
 */
function onToggle(key: string, next: string[]) {
  if (next.includes(key)) {
    // Added: pull in what it implies (its read, its module gate).
    selected.value = closePermissions(next, catalogKeys.value)
    return
  }
  // Removed: drop what depended on it. Unticking `read` unticks `manage`;
  // unticking a gate empties its module. The rule is that they rise and fall
  // together, not that read cannot be removed.
  const doomed = new Set(dependentsOf(key, catalogKeys.value))
  selected.value = next.filter((k) => !doomed.has(k))
}

/** One box ticked or unticked: the selection it would leave, through the cascades above. */
function setChecked(key: string, on: boolean | 'indeterminate') {
  onToggle(key, toggleIn(selected.value, key, on))
}

// ── Self-lockout warning ─────────────────────────────────────────────────────
// Editing a role you hold that carries authz.manage risks locking yourself out.
const isOwnManageRole = computed(() =>
  myRoles.value.includes(roleKey.value) && baseSelected.includes(AUTHZ_MANAGE),
)

// ── Save ─────────────────────────────────────────────────────────────────────
const dirty = computed(() =>
  description.value.trim() !== baseDescription
  || [...selected.value].sort().join('|') !== baseSelected.join('|'),
)
const saving = ref(false)

async function onSave() {
  if (!role.value || !canManage.value || !dirty.value || saving.value) return
  saving.value = true
  try {
    if (description.value.trim() !== baseDescription) {
      await updateRole(roleKey.value, description.value.trim() || null)
    }
    // Closed AGAIN here, on the set being sent rather than on the controls that
    // produced it. The handlers are a convenience for the person clicking; this
    // is the correctness boundary, and it is what stands between the rules and
    // a stale draft or a future control that forgets them.
    const payload = closePermissions(selected.value, catalogKeys.value)
    await setRolePermissions(roleKey.value, payload)
    selected.value = payload
    corrected.value = []
    baseDescription = description.value.trim()
    // The CLOSED set becomes the baseline, or the page stays dirty against
    // something the server no longer has.
    baseSelected = [...payload].sort()
    toast.success('Role saved', roleKey.value)
  }
  finally {
    saving.value = false
  }
}

// ── Delete ───────────────────────────────────────────────────────────────────
const deleting = ref(false)
function confirmDelete() {
  confirm.require({
    header: `Delete ${roleKey.value}?`,
    message: 'This removes the role. If it is still assigned to users, the server will reject it until they are unassigned.',
    acceptLabel: 'Delete role',
    rejectLabel: 'Cancel',
    acceptProps: { severity: 'danger' },
    rejectProps: { severity: 'secondary', text: true },
    accept: () => void doDelete(),
  })
}
async function doDelete() {
  if (deleting.value) return
  deleting.value = true
  try {
    await deleteRole(roleKey.value)
    toast.success('Role deleted', roleKey.value)
    navigateTo('/system-settings/roles')
  }
  catch {
    // useApi surfaced the server reason (409 assigned / 403 bootstrap).
  }
  finally {
    deleting.value = false
  }
}
</script>

<template>
  <section class="space-y-5">
    <div v-if="loading" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <AppEmptyState v-else-if="!role" icon="i-lucide-triangle-alert" title="Role not found" subtitle="This role does not exist." />

    <template v-else>
      <div class="flex flex-wrap items-center justify-between gap-3">
        <div class="min-w-0">
          <h2 class="font-mono text-lg font-bold text-surface-900 dark:text-surface-50">{{ role.key }}</h2>
          <p v-if="role.key === BOOTSTRAP_ROLE_KEY" class="text-2xs text-surface-400">Bootstrap role. Cannot be deleted.</p>
        </div>
        <div class="flex items-center gap-2">
          <UButton
            v-if="canManage && role.key !== BOOTSTRAP_ROLE_KEY"
            color="error"
            variant="outline"
            label="Delete"
            icon="i-lucide-trash-2"
            :loading="deleting"
            @click="confirmDelete"
          />
          <!-- HIDDEN without manage, not disabled. A greyed Save offers an
               action that will never become available to this caller — the
               `dirty` disable is different, because that one clears by typing. -->
          <UButton
            v-if="canManage"
            label="Save Changes"
            icon="i-lucide-check"
            :disabled="!dirty"
            :loading="saving"
            @click="onSave"
          />
        </div>
      </div>

      <!-- role/aria-live/aria-atomic: the live-region semantics PrimeVue's Message
           carried; UAlert renders none, so without them a screen reader never
           announces this. -->
      <UAlert
        v-if="isOwnManageRole"
        color="warning"
        variant="subtle"
        role="alert"
        aria-live="assertive"
        aria-atomic="true"
      >
        <template #description>
          You hold this role and it carries <span class="font-mono">authz.manage</span>. Removing that permission could lock you out.
        </template>
      </UAlert>

      <AppCard>
        <div class="space-y-6">
          <div class="flex flex-col gap-1 md:w-1/2">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Description</label>
            <UInput v-model="description" :disabled="!canManage" placeholder="What this role is for" />
          </div>

          <section>
            <h3 class="mb-3 text-2xs font-semibold uppercase tracking-widest text-surface-400">Permissions</h3>

            <!-- Why this page can open with unsaved changes nobody made. The
                 role was stored before these rules existed and the server has
                 never enforced them, so it held a permission without one it
                 depends on. Ticked here, not written: the save button is the
                 only thing that changes the role. -->
            <div
              v-if="corrected.length"
              class="mb-4 border border-amber-200 bg-amber-50 px-4 py-3 text-xs leading-relaxed text-amber-800 dark:border-amber-900/60 dark:bg-amber-950/30 dark:text-amber-200"
            >
              <p class="font-semibold">This role was missing permissions it depends on</p>
              <p class="mt-1">
                Managing something requires reading it, and any permission in a module
                requires that module's access. The missing ones are ticked below and are
                not saved yet:
                <span class="font-mono">{{ corrected.join(', ') }}</span>
              </p>
            </div>

            <!-- One card per module: gate toggle + a resource × action matrix. -->
            <div class="grid grid-cols-1 gap-4 lg:grid-cols-2">
              <div
                v-for="group in moduleGroups"
                :key="group.module"
                class="overflow-hidden border border-surface-200 dark:border-surface-700"
              >
                <div class="flex items-center justify-between gap-3 border-b border-surface-100 bg-surface-50 px-4 py-2.5 dark:border-surface-700 dark:bg-surface-800/50">
                  <span class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">{{ moduleLabel(group.module) }}</span>
                  <UTooltip v-if="group.gate" :text="descByKey.get(group.gate) ?? undefined" :content="{ side: 'left' }">
                    <label class="flex items-center gap-2 text-2xs text-surface-500 dark:text-surface-400">
                      Access
                      <UCheckbox
                        :model-value="selected.includes(group.gate)"
                        :disabled="!canManage"
                        :aria-label="descByKey.get(group.gate) ?? group.gate"
                        @update:model-value="setChecked(group.gate!, $event)"
                      />
                    </label>
                  </UTooltip>
                </div>

                <table class="w-full text-[13px]">
                  <thead>
                    <tr class="border-b border-surface-100 text-surface-400 dark:border-surface-700">
                      <th class="px-4 py-1.5 text-left font-medium">Resource</th>
                      <th v-for="a in group.actions" :key="a" class="px-3 py-1.5 text-center font-medium">{{ actionLabel(a) }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    <tr v-for="row in group.rows" :key="row.resource" class="border-b border-surface-100 last:border-b-0 dark:border-surface-700">
                      <td class="px-4 py-2 font-medium text-surface-800 dark:text-surface-200">{{ rowLabel(row.resource) }}</td>
                      <td v-for="a in group.actions" :key="a" class="px-3 py-2 text-center">
                        <UTooltip v-if="row.byAction[a]" :text="descByKey.get(row.byAction[a]) ?? undefined" :content="{ side: 'top' }">
                          <span>
                            <UCheckbox
                              :model-value="selected.includes(row.byAction[a])"
                              :disabled="!canManage"
                              :aria-label="descByKey.get(row.byAction[a]) ?? row.byAction[a]"
                              @update:model-value="setChecked(row.byAction[a]!, $event)"
                            />
                          </span>
                        </UTooltip>
                        <span v-else class="text-surface-300">—</span>
                      </td>
                    </tr>
                  </tbody>
                </table>
              </div>
            </div>
          </section>
        </div>
      </AppCard>
    </template>
  </section>
</template>
