<script setup lang="ts">
/**
 * /system-settings/catalogues/{key} — one catalogue, curated or read-only.
 *
 * ONE PAGE FOR BOTH GROUPS. A code-defined catalogue is not a different screen:
 * it is this screen with no controls and a sentence saying where its values
 * live. Two pages would let them drift into looking like unrelated features,
 * when the point of the rail's split is that they are the same kind of thing
 * with different ownership.
 *
 * THE PAGE WRITES; the modal only collects. Same division `documents-module`
 * settled on — the surface owns the store, so the form never learns which one.
 *
 * IN `layers/identity` RATHER THAN `layers/catalogues`, though every other file
 * this page uses lives there. `pages/` merges across layers, so hosting it in
 * the catalogues layer would resolve — but every layer here owns exactly one URL
 * root named after it, and `/system-settings` is identity's. Two layers writing
 * into one namespace ends that for a single route's convenience; importing
 * across layers, which this codebase does everywhere, costs nothing.
 *
 * TITLED `System Settings`, not `Catalogues`. The tab strip below the title says
 * which tab this is; a title that changed with the tab would read as having
 * navigated away from the page rather than within it.
 */
import { useCatalogueAdminStore } from '~~/layers/catalogues/stores/useCatalogueAdminStore'
import { useAssessmentCriteriaStore } from '~~/layers/catalogues/stores/useAssessmentCriteriaStore'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import { curatedByKey, CODE_CATALOGUES } from '~~/layers/catalogues/constants/catalogue-registry'
import type { CatalogueRow, CreateCatalogueRow } from '~~/layers/catalogues/types/catalogue-admin'
import type { AssessmentCriterion } from '~~/layers/catalogues/types/assessment-criteria'
import type { CatalogueKey } from '~~/layers/shared/types/catalogue'
import { systemSettingsTabGuard } from '~~/layers/identity/composables/useSystemSettingsTabs'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import type { AppDataTableColumn } from '~~/layers/shared/components/AppDataTable.vue'

definePageMeta({
  title: 'System Settings',
  subtitle: 'Reference data used across the workspace',
  layout: 'dashboard',
  middleware: systemSettingsTabGuard('catalogues'),
})

const route = useRoute()
const admin = useCatalogueAdminStore()
const criteria = useAssessmentCriteriaStore()
const directory = useCataloguesStore()
const toast = useAppToast()
const { formatDateTime } = useAppFormatters()
const { hasPermission } = useMyAccess()

const canManage = computed(() => hasPermission(srmPerm('catalogues', 'manage')))

const key = computed(() => String(route.params.key))
const curated = computed(() => curatedByKey(key.value))
const codeEntry = computed(() => CODE_CATALOGUES.find((c) => c.key === key.value))

/** Read-only catalogues come from the DIRECTORY — they have no admin route. */
const codeRows = computed(() => directory.options(key.value as CatalogueKey))

const showRetired = ref(false)
const visibleRows = computed(() =>
  showRetired.value ? admin.rows : admin.rows.filter((r) => r.isActive),
)

/**
 * PARTNER TYPES ARE THE ONE CATALOGUE WITH A SECOND SURFACE.
 *
 * Its rows carry assessment criteria, and a criterion means nothing apart from
 * the type it hangs off — so the two are curated together rather than on two
 * screens a reader has to hold in their head at once.
 *
 * The special case is exactly this flag and the one conditional it drives in the
 * template, which swaps the whole body for the accordion. Branching through the
 * table instead would put "unless it is partner types" in a dozen places, which
 * is the drift the header above warns about.
 */
const isPartnerTypes = computed(() => key.value === 'partnerType')

function loadCurrent() {
  showRetired.value = false
  // A parent belongs to the catalogue that was being viewed, not to the next
  // one. Carrying it across would scope Cities to whatever country was chosen
  // before, or worse, survive onto a catalogue that has no parent at all.
  admin.parentId = null
  if (curated.value) {
    // The chooser's options come from the DIRECTORY, not from the admin list:
    // scoping to a country is a form-level act, and an administrator picking
    // one has no reason to be offered retired countries to file cities under.
    if (curated.value.parent) directory.ensureLoaded([curated.value.parent.key])
    admin.loadFor(curated.value.key)
  }
  else if (codeEntry.value) directory.ensureLoaded([codeEntry.value.key])
  // The criteria of every type at once — the accordion joins them onto the rows.
  if (isPartnerTypes.value) criteria.load()
}
onMounted(loadCurrent)
// The rail navigates without unmounting the page, so the route change is what
// drives the reload.
watch(key, loadCurrent)

// ── Add and rename ──────────────────────────────────────────────────────────
const showModal = ref(false)
const editing = ref<CatalogueRow | null>(null)

/**
 * One dialog, two subjects on the partner-types screen: the TYPE itself, and a
 * CRITERION under one type. The mode says which the submit belongs to — without
 * it the handler would have to guess from whichever ref happened to be set.
 */
const modalMode = ref<'row' | 'criterion'>('row')
/** Which type a new criterion goes under. Null while renaming one. */
const criterionParent = ref<CatalogueRow | null>(null)
const editingCriterion = ref<AssessmentCriterion | null>(null)

/**
 * The duplicate check's SCOPE.
 *
 * Criterion names are unique PER TYPE: the same name under two types is two
 * legitimate rows. Handing the dialog every criterion would refuse a name the
 * server accepts — teaching a rule the system does not have, which is worse than
 * not checking at all. For a catalogue row the scope is the catalogue, as before.
 */
const existingForModal = computed<CatalogueRow[]>(() => {
  if (modalMode.value !== 'criterion') return admin.rows
  const typeId = criterionParent.value?.id ?? editingCriterion.value?.partnerTypeId
  return typeId ? criteria.forType(typeId) : []
})

/**
 * What the dialog seeds its draft from. A criterion is structurally a catalogue
 * row plus `partnerTypeId`, so it satisfies the prop without a conversion — the
 * dialog reads a name and an id and never asks what kind of row it holds.
 */
const modalRow = computed<CatalogueRow | null>(() =>
  modalMode.value === 'criterion' ? editingCriterion.value : editing.value,
)

function resetModalTargets() {
  editing.value = null
  criterionParent.value = null
  editingCriterion.value = null
}

function openAdd() {
  resetModalTargets()
  modalMode.value = 'row'
  showModal.value = true
}
function openEdit(row: CatalogueRow) {
  resetModalTargets()
  modalMode.value = 'row'
  editing.value = row
  showModal.value = true
}

function openAddCriterion(type: CatalogueRow) {
  resetModalTargets()
  modalMode.value = 'criterion'
  criterionParent.value = type
  showModal.value = true
}
function openEditCriterion(criterion: AssessmentCriterion) {
  resetModalTargets()
  modalMode.value = 'criterion'
  editingCriterion.value = criterion
  showModal.value = true
}

/** Retiring or restoring a criterion. Same reasoning as a row: no confirmation. */
async function toggleCriterion(criterion: AssessmentCriterion, isActive: boolean) {
  const res = await criteria.setActive(criterion, isActive)
  if (!res.isSuccess) return
  toast.success(isActive ? 'Criterion restored' : 'Criterion retired')
}

/**
 * Adding and renaming CRITERIA. Split from `onSubmit` rather than branching
 * inside it: the two write to different stores with different scopes, and one
 * function reading two sets of refs is where a rename lands on the wrong thing.
 */
async function submitCriterion(payloads: CreateCatalogueRow[]) {
  const row = editingCriterion.value
  if (row) {
    // Full replacement — `isActive` rides along, or the rename would retire it.
    const res = await criteria.update(row.id, { name: payloads[0]!.name, isActive: row.isActive })
    if (!res.isSuccess) return
    toast.success('Criterion renamed')
    showModal.value = false
    return
  }

  const type = criterionParent.value
  if (!type) return

  const res = await criteria.create(type.id, payloads.map((p) => ({ name: p.name })))
  if (!res.isSuccess) return

  const { created, skipped } = res.data
  // The toast reports the DIFF, not the draft: `201` with no body says nothing
  // about which names the server skipped, and it skips per TYPE.
  if (!created.length) {
    toast.info(
      skipped.length === 1
        ? `${skipped[0]} is already under ${type.name}`
        : `Everything was already under ${type.name}`,
      skipped.length > 1 ? skipped.join(', ') : undefined,
    )
    return
  }
  toast.success(
    created.length === 1 ? 'Criterion added' : `${created.length} criteria added`,
    skipped.length ? `Already there: ${skipped.join(', ')}` : undefined,
  )
  showModal.value = false
}

async function onSubmit(payloads: CreateCatalogueRow[]) {
  if (modalMode.value === 'criterion') return submitCriterion(payloads)

  const row = editing.value

  if (row) {
    // A rename replaces EVERY editable field, so `isActive` rides along
    // unchanged — sending only the name would retire the row. One row, because
    // `PUT` addresses one id and the dialog pins the list at one when editing.
    const res = await admin.update(row.id, { ...payloads[0]!, isActive: row.isActive })
    if (!res.isSuccess) return
    toast.success('Row updated')
    showModal.value = false
    return
  }

  const res = await admin.create(payloads)
  if (!res.isSuccess) return

  const { created, skipped } = res.data

  /**
   * THE TOAST REPORTS THE DIFF, NOT THE DRAFT. The endpoint answers `201` with
   * no body and skips names that already exist, so "3 added" after one was
   * skipped is a lie the caller has no way to detect. What was skipped is named
   * rather than counted — a count leaves them scanning the list to find which.
   */
  if (!created.length) {
    toast.info(
      skipped.length === 1 ? `${skipped[0]} is already here` : 'Everything was already here',
      skipped.length > 1 ? skipped.join(', ') : undefined,
    )
    // Left OPEN: nothing was created, so the draft is what the caller has to fix.
    return
  }

  toast.success(
    created.length === 1 ? 'Row added' : `${created.length} rows added`,
    skipped.length ? `Already here: ${skipped.join(', ')}` : undefined,
  )
  showModal.value = false
}

/**
 * NO CONFIRMATION, and that is deliberate. Retiring is reversible by the control
 * beside it — it removes nothing, it stops the row being offered on new records
 * while leaving it on every record that already uses it. A confirmation earns
 * its place when something cannot be undone; here it would teach callers to
 * dismiss confirmations.
 */
async function toggleActive(row: CatalogueRow) {
  const res = await admin.setActive(row, !row.isActive)
  // A row in use is refused by a foreign key. Nothing reports usage in advance,
  // so the refusal IS the answer — already surfaced by useApi.
  if (!res.isSuccess) return
  toast.success(row.isActive ? 'Row retired' : 'Row restored')
}

const columns = computed<AppDataTableColumn[]>(() => [
  { key: 'name', header: 'Name' },
  ...(curated.value?.shape === 'name+code' ? [{ key: 'code', header: 'Code', class: 'whitespace-nowrap', style: 'width: 1%' }] : []),
  { key: 'last-modified', header: 'Last modified', class: 'whitespace-nowrap', style: 'width: 1%' },
  ...(canManage.value ? [{ key: 'actions', class: 'whitespace-nowrap', style: 'width: 1%' }] : []),
])
</script>

<template>
  <section>
    <SystemSettingsTabs />

    <div class="grid grid-cols-1 gap-6 lg:grid-cols-[16rem_1fr]">
      <aside class="lg:sticky lg:top-4 lg:self-start">
        <CatalogueRail :selected="key" />
      </aside>

      <!-- ── A curated catalogue ─────────────────────────────────────────── -->
      <AppCard v-if="curated" flush>
        <div
          class="flex flex-wrap items-start justify-between gap-3 border-b border-surface-100 px-4 py-3 dark:border-surface-700"
        >
          <div class="min-w-0 flex-1">
            <div class="flex items-center gap-2">
              <UIcon :name="curated.icon" class="text-sm text-surface-400" />
              <h2 class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">
                {{ curated.label }}
              </h2>
              <span class="text-2xs text-surface-400">{{ visibleRows.length }}</span>
            </div>
            <!-- Where the values end up. Nothing in the contract reports usage,
                 and the foreign key that refuses a retire only speaks after the
                 attempt — so this is the part of the answer available in
                 advance. Clamped: two lines, never pushing the table down. -->
            <p class="mt-1 line-clamp-2 max-w-2xl text-[11.5px] leading-snug text-surface-500 dark:text-surface-400">
              {{ curated.usage }}
            </p>
            <!-- The second surface, said where there is room for it. It does not
                 belong in `usage`, which is capped at two lines on the narrowest
                 pane and answers a different question — where the VALUES end up,
                 not what else this screen curates. -->
            <p v-if="isPartnerTypes" class="mt-1 max-w-2xl text-[11.5px] leading-snug text-surface-500 dark:text-surface-400">
              Each type also carries the criteria a partner of that type is assessed on. Expand a type
              to curate them — the same name under two types is two separate criteria.
            </p>
          </div>

          <div class="flex items-center gap-3">
            <!-- A PARENTED catalogue is scoped before it is listed. The admin
                 list answers 400 without its parent, so this is not a filter
                 over rows already fetched — it is what makes the fetch legal. -->
            <USelectMenu
              v-if="curated.parent"
              :model-value="admin.parentId"
              :items="directory.options(curated.parent.key)"
              label-key="name"
              value-key="id"
              :placeholder="`Select ${curated.parent.label.toLowerCase()}`"
              class="w-56"
              clear
              @update:model-value="admin.setParent($event)"
            />
            <div class="flex items-center gap-2">
              <USwitch id="show-retired" v-model="showRetired" />
              <label for="show-retired" class="text-xs text-surface-500 dark:text-surface-400">
                Show retired
              </label>
            </div>
            <UButton
              v-if="canManage"
              label="Add"
              icon="i-lucide-plus"
              :disabled="!!curated.parent && !admin.parentId"
              @click="openAdd"
            />
          </div>
        </div>

        <!--
          THE ONE SPECIAL CASE, and it is a swap rather than a branch: partner
          types carry assessment criteria, so their rows are curated as an
          accordion whose panels hold the criteria of each. Everything below this
          block serves the other ten catalogues unchanged.
        -->
        <div v-if="isPartnerTypes" class="p-4">
          <AssessmentCriteriaAccordion
            :partner-types="visibleRows"
            :criteria="criteria.rows"
            :loading="admin.loading || criteria.loading"
            :can-manage="canManage"
            :show-retired="showRetired"
            @add="openAddCriterion"
            @edit="openEditCriterion"
            @set-active="toggleCriterion"
            @edit-type="openEdit"
            @set-type-active="(row) => toggleActive(row)"
          />
        </div>

        <div v-else-if="admin.loading && !admin.rows.length" class="flex justify-center py-12">
          <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
        </div>

        <!-- Two different silences, and conflating them would be the whole
             mistake: "nothing chosen" is not "nothing there". -->
        <AppEmptyState
          v-else-if="curated.parent && !admin.parentId"
          compact
          :icon="curated.icon"
          :title="`Choose a ${curated.parent.label.toLowerCase()}`"
          :subtitle="`${curated.label} are listed one ${curated.parent.label.toLowerCase()} at a time.`"
        />

        <AppEmptyState
          v-else-if="!visibleRows.length"
          compact
          :icon="curated.icon"
          :title="`No ${curated.label.toLowerCase()} yet`"
          subtitle="Add the first one — it becomes available everywhere this catalogue is used."
        />

        <AppDataTable
          v-else
          :value="visibleRows"
          data-key="id"
          variant="flush" :columns="columns"
        >
          <template #name-cell="{ row: data }: { row: CatalogueRow }">
              <!-- Retired rows are muted rather than hidden — the same dimming
                   the lists use for abandoned records. -->
              <div :class="data.isActive ? '' : 'opacity-55'">
                <p class="text-[13px] font-medium text-surface-800 dark:text-surface-200">
                  {{ data.name }}
                  <span v-if="!data.isActive" class="ml-1.5 text-2xs font-normal text-surface-400">retired</span>
                </p>
                <p v-if="data.description" class="truncate text-2xs text-surface-400">
                  {{ data.description }}
                </p>
              </div>
            </template>

          <template #code-cell="{ row: data }: { row: CatalogueRow }">
              <span class="font-mono text-xs text-surface-500 dark:text-surface-400">{{ data.code }}</span>
            </template>

          <template #last-modified-cell="{ row: data }: { row: CatalogueRow }">
              <span class="flex items-center gap-1.5 whitespace-nowrap text-2xs tabular-nums text-surface-400">
                <UIcon name="i-lucide-calendar" class="text-2xs" />
                {{ data.lastModifiedOnUtc ? formatDateTime(data.lastModifiedOnUtc) : formatDateTime(data.createdOnUtc) }}
              </span>
            </template>

          <template #actions-cell="{ row: data }: { row: CatalogueRow }">
              <div class="flex items-center justify-end gap-1">
                <UTooltip text="Edit" :content="{ side: 'top' }">
                  <UButton
                    icon="i-lucide-pencil"
                    color="neutral"
                    variant="ghost"
                    square
                    aria-label="Edit"
                    @click="openEdit(data)"
                  />
                </UTooltip>
                <!-- Retire, never delete: this contract has no DELETE, and the
                     row stays on everything already referencing it. -->
                <UTooltip :text="data.isActive ? 'Retire' : 'Restore'" :content="{ side: 'top' }">
                  <UButton
                    :icon="data.isActive ? 'i-lucide-eye-off' : 'i-lucide-undo-2'"
                    color="neutral"
                    variant="ghost"
                    square
                    :aria-label="data.isActive ? 'Retire' : 'Restore'"
                    :loading="admin.saving"
                    @click="toggleActive(data)"
                  />
                </UTooltip>
              </div>
            </template>
        </AppDataTable>
      </AppCard>

      <!-- ── A code-defined catalogue ────────────────────────────────────── -->
      <AppCard v-else-if="codeEntry" flush>
        <div class="border-b border-surface-100 px-4 py-3 dark:border-surface-700">
          <div class="flex items-center gap-2">
            <UIcon :name="codeEntry.icon" class="text-sm text-surface-400" />
            <h2 class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">
              {{ codeEntry.label }}
            </h2>
            <span class="text-2xs text-surface-400">{{ codeRows.length }}</span>
          </div>
          <!-- Said here too. A closed set cannot be edited, but knowing where it
               lands is what tells someone whether they are in the right place. -->
          <p class="mt-1 line-clamp-2 max-w-2xl text-[11.5px] leading-snug text-surface-500 dark:text-surface-400">
            {{ codeEntry.usage }}
          </p>
        </div>

        <!-- Stated as a fact about where these live, not as an apology or an
             error. There is no admin endpoint for them and never will be. -->
        <p
          class="flex items-start gap-2 border-b border-surface-100 bg-surface-50 px-4 py-3 text-xs text-surface-500 dark:border-surface-700 dark:bg-surface-900/40 dark:text-surface-400"
        >
          <UIcon name="i-lucide-lock" class="mt-0.5 text-xs" />
          <span>
            Defined in code. These values are fixed by the application and cannot be added to,
            renamed or retired here — they are listed so you can see exactly what the workspace uses.
          </span>
        </p>

        <ul class="divide-y divide-surface-100 dark:divide-surface-700">
          <li
            v-for="item in codeRows"
            :key="item.id"
            class="flex items-center justify-between gap-3 px-4 py-2.5"
          >
            <span class="text-[13px] text-surface-700 dark:text-surface-300">{{ item.name }}</span>
            <span class="font-mono text-2xs text-surface-400">{{ item.id }}</span>
          </li>
        </ul>
      </AppCard>

      <!-- A key in neither group: a stale link or a typed address. -->
      <AppCard v-else>
        <AppEmptyState
          icon="i-lucide-circle-help"
          title="No such catalogue"
          subtitle="Pick one from the list."
        />
      </AppCard>
    </div>

    <CatalogueRowModal
      v-if="curated && canManage"
      v-model:visible="showModal"
      :catalogue="curated"
      :row="modalRow"
      :existing="existingForModal"
      :saving="admin.saving"
      @submit="onSubmit"
    />
  </section>
</template>
