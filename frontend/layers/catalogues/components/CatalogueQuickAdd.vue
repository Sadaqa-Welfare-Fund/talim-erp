<script setup lang="ts">
/**
 * CatalogueQuickAdd — wraps a code-carrying catalogue field (campaign type, country, currency) so a catalogue manager
 * can add a missing row through the Catalogues screen's own `CatalogueRowModal` without leaving the form.
 *
 *   <CatalogueQuickAdd catalogue="country" @created="rows => form.countryId = rows[0]!.id">
 *     <USelectMenu ...>
 *       <template #empty="{ searchTerm }"><CatalogueQuickAddEmpty :search="searchTerm" /></template>
 *     </USelectMenu>
 *   </CatalogueQuickAdd>
 *
 * WHY A DIALOG AND NOT THE FIELD'S CREATE ITEM (`CatalogueSelect`): these rows need a three-letter code that cannot be
 * derived from what was typed, so the field cannot create one from its search alone. The search seeds the name.
 *
 * TWO PIECES because the empty state lives inside the menu's popover, which unmounts when it closes — and opening a
 * dialog closes it. The dialog has to belong to something outside the popover: this wrapper.
 *
 * DOES NOT USE `useCatalogueAdminStore`. That store holds the ONE catalogue the Catalogues screen has in view; a form
 * writing through it would re-point that screen. The same before/after comparison is done here instead, because the
 * create endpoint answers `201` with no body and skips rows whose name or code already exists.
 */
import { curatedByKey } from '~~/layers/catalogues/constants/catalogue-registry'
import { CATALOGUE_ROUTES } from '~~/layers/catalogues/constants/catalogue-routes'
import type { CatalogueRow, CreateCatalogueRow } from '~~/layers/catalogues/types/catalogue-admin'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { QUICK_ADD_KEY } from '~~/layers/catalogues/composables/quickAddContext'

export type QuickAddKey = 'campaignType' | 'country' | 'currency'

const props = defineProps<{ catalogue: QuickAddKey }>()

/**
 * The rows this add created — several when the dialog's "Add Another" was used. Rows rather than ids because a field
 * may bind by code (the bank account's currency does).
 */
const emit = defineEmits<{ created: [rows: CatalogueRow[]] }>()

const entry = curatedByKey(props.catalogue)!
const { hasPermission } = useMyAccess()
const canAdd = computed(() => hasPermission(srmPerm('catalogues', 'manage')))
const cat = useCataloguesStore()
const toast = useAppToast()

const open = ref(false)
/** What the field had typed when Add was pressed; seeds the dialog's first name. */
const search = ref('')
const saving = ref(false)
/** The admin list, retired rows included, so the dialog's duplicate check sees every name. */
const rows = ref<CatalogueRow[]>([])

/** Code where the shape has one, as the server dedupes — currencies are not unique by name. */
const identity = (r: { name: string, code?: string | null }) => (r.code || r.name).trim().toLowerCase()

function listAll() {
  return useApi().get<CatalogueRow[]>(CATALOGUE_ROUTES.list(entry.route))
}

async function onOpen(term: string) {
  search.value = term
  open.value = true
  try {
    rows.value = await listAll()
  }
  catch {
    // useApi surfaced it; the dialog still works, and the server is the real duplicate check.
  }
}

provide(QUICK_ADD_KEY, { label: entry.label.toLowerCase(), canAdd, add: onOpen })

async function onSubmit(payloads: CreateCatalogueRow[]) {
  saving.value = true
  try {
    const before = new Set(rows.value.map(identity))
    await useApi().post(CATALOGUE_ROUTES.create(entry.route), payloads)
    rows.value = await listAll()
    await cat.ensureLoaded([props.catalogue], { force: true })

    const wanted = new Set(payloads.map(identity))
    const created = rows.value.filter(r => wanted.has(identity(r)) && !before.has(identity(r)))
    const skipped = payloads.filter(p => before.has(identity(p))).map(p => p.name)

    if (!created.length) {
      // Left open: nothing was created, so the draft is what the caller has to fix. A retired row is restored in
      // System Settings, not here.
      toast.info('Already in this catalogue', `${skipped.join(', ')} — retired rows are restored in System Settings`)
      return
    }
    toast.success(
      created.length === 1 ? `${created[0]!.name} added` : `${created.length} rows added`,
      skipped.length ? `Already here: ${skipped.join(', ')}` : undefined,
    )
    emit('created', created)
    open.value = false
  }
  catch {
    // useApi surfaced the error; the dialog stays open with the draft.
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <slot />
  <CatalogueRowModal
    v-if="canAdd"
    v-model:visible="open"
    :catalogue="entry"
    :existing="rows"
    :saving="saving"
    :initial-name="search"
    @submit="onSubmit"
  />
</template>
