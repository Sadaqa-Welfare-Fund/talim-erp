<script setup lang="ts">
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import type { Role } from '~~/layers/identity/types/access'
import { useIdentityAdmin } from '~~/layers/identity/composables/useIdentityAdmin'
import { systemSettingsTabGuard } from '~~/layers/identity/composables/useSystemSettingsTabs'
import { AUTHZ_MANAGE, BOOTSTRAP_ROLE_KEY } from '~~/layers/identity/constants/authz-permissions'
import type { AppDataTableColumn } from '~~/layers/shared/components/AppDataTable.vue'

/**
 * The Roles tab of System Settings.
 *
 * The guard is the TAB's, not a bare `authz.read` check: a caller without roles
 * access who holds catalogues access belongs on the other tab, not at `/`.
 */
definePageMeta({
  title: 'System Settings',
  subtitle: 'Roles & permissions',
  layout: 'dashboard',
  middleware: systemSettingsTabGuard('roles'),
})

const { listRoles, createRole } = useIdentityAdmin()
const { hasPermission } = useMyAccess()
const toast = useAppToast()

const canManage = computed(() => hasPermission(AUTHZ_MANAGE))

const roles = ref<Role[]>([])
const loading = ref(false)
/**
 * A read that fails must not read as a system that is empty.
 *
 * Without this the table falls to its `#empty` slot, which INVITES THE READER TO
 * ACT — "no roles yet, create one" — after a request that simply did not return.
 * The toast naming the real failure has faded by then, and what is left asserts
 * something false about the system.
 *
 * NOT the rule for writes, and the difference is where it leaves the user: a
 * rejected create keeps its dialog and its draft, so the user is looking at what
 * they typed. A rejected read leaves them looking at a claim.
 */
const failed = ref(false)
async function load() {
  loading.value = true
  failed.value = false
  try {
    roles.value = await listRoles()
  }
  catch {
    // useApi already surfaced the server's reason; this only stops the empty
    // state from claiming the catalogue is empty.
    failed.value = true
    roles.value = []
  }
  finally {
    loading.value = false
  }
}
onMounted(load)


// ── New role ─────────────────────────────────────────────────────────────────
const showCreate = ref(false)
const form = reactive({ key: '', description: '' })
const creating = ref(false)
const keyValid = computed(() => /^[a-z0-9][a-z0-9-]*$/.test(form.key.trim()))

function openCreate() {
  form.key = ''
  form.description = ''
  showCreate.value = true
}

async function submitCreate() {
  if (!keyValid.value || creating.value) return
  creating.value = true
  try {
    const created = await createRole({ key: form.key.trim(), description: form.description.trim() || null })
    showCreate.value = false
    toast.success('Role created', created.key)
    navigateTo(`/system-settings/roles/${created.key}`)
  }
  finally {
    creating.value = false
  }
}

const columns: AppDataTableColumn[] = [
  { key: 'role', header: 'Role' },
  { key: 'description', header: 'Description' },
  { key: 'actions', class: 'w-12' },
]
</script>

<template>
  <section class="space-y-5">
    <SystemSettingsTabs />

    <div class="flex items-center justify-between gap-3">
      <p class="text-[13px] text-surface-500 dark:text-surface-400">
        {{ roles.length }} {{ roles.length === 1 ? 'role' : 'roles' }} · a role bundles permissions and is assigned to users
      </p>
      <UButton v-if="canManage" label="New Role" icon="i-lucide-plus" @click="openCreate" />
    </div>

    <AppCard flush>
      <AppDataTable :value="roles" :loading="loading" data-key="id" variant="flush" :columns="columns">
        <template #empty>
          <!-- Two different sentences, because they are two different facts. -->
          <AppEmptyState
            v-if="!loading && failed"
            compact
            icon="i-lucide-triangle-alert"
            title="Roles could not be loaded"
            subtitle="The request did not complete. Reload to try again."
          />
          <AppEmptyState v-else-if="!loading" compact icon="i-lucide-users" title="No roles yet" subtitle="Create a role to bundle permissions." />
        </template>

        <template #role-cell="{ row: data }: { row: Role }">
            <NuxtLink :to="`/system-settings/roles/${data.key}`" class="flex items-center gap-2">
              <span class="font-mono text-[13px] font-semibold text-primary-600 hover:underline dark:text-primary-400">{{ data.key }}</span>
              <UTooltip v-if="data.key === BOOTSTRAP_ROLE_KEY" text="Bootstrap role. Cannot be deleted." :content="{ side: 'top' }">
                <span
                  class="bg-surface-100 px-1.5 py-0.5 text-[10px] font-medium text-surface-500 dark:bg-surface-800"
                >bootstrap</span>
              </UTooltip>
            </NuxtLink>
          </template>

        <template #description-cell="{ row: data }: { row: Role }">
            <span class="text-[13px] text-surface-600 dark:text-surface-400">{{ data.description || '—' }}</span>
          </template>

        <template #actions-cell>
            <UIcon name="i-lucide-chevron-right" class="text-xs text-surface-400" />
          </template>
      </AppDataTable>
    </AppCard>

    <UModal
      v-model:open="showCreate"
      title="New role"
      class="sm:max-w-[30rem]"
      :content="keepOpenOnOutsideClick"
    >
      <template #body>
        <div class="flex flex-col gap-4">
          <div class="flex flex-col gap-1">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Key *</label>
            <UInput v-model="form.key" placeholder="partner-manager" :color="(!!form.key && !keyValid) ? 'error' : undefined" :highlight="!!form.key && !keyValid" />
            <small class="text-surface-400">Lowercase, digits and hyphens. Immutable after creation.</small>
          </div>
          <div class="flex flex-col gap-1">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Description</label>
            <UInput v-model="form.description" placeholder="Manages partners" />
          </div>
        </div>
      </template>
      <template #footer>
        <UButton color="neutral" variant="ghost" label="Cancel" @click="showCreate = false" />
        <UButton label="Create Role" icon="i-lucide-check" :disabled="!keyValid" :loading="creating" @click="submitCreate" />
      </template>
    </UModal>
  </section>
</template>
