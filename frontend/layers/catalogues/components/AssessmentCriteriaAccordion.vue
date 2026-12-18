<script setup lang="ts">
/**
 * Partner types and their assessment criteria, on one surface: one panel per
 * type, its own controls in the header, its criteria inside.
 *
 * ONE SCREEN RATHER THAN TWO, and the criteria were briefly given a page of
 * their own before this. Two screens made the reader open one to see a type and
 * another to see what that type is evaluated on, when a criterion has no meaning
 * apart from its type. The cost is a special case inside `[key].vue`, which
 * serves the other ten catalogues with none — contained to a single conditional
 * that swaps the whole body for this component rather than branching through it.
 *
 * IT IS DRIVEN BY THE PARTNER TYPES AND JOINED TO THE CRITERIA, never assembled
 * from the criteria alone. That direction is the whole component. The criteria
 * arrive as one flat list, so a partner type with no criteria appears NOWHERE in
 * it — and built from the rows, that type would vanish from the very screen
 * whose job is to give it its first criterion. It would also vanish invisibly:
 * seeded data has criteria everywhere, so nothing in development would show it.
 *
 * THE TYPES COME FROM THE ADMIN ROUTE, not from the directory. A retired partner
 * type still has criteria that still need curating, and the directory serves the
 * app's forms — active rows only. Sourced there, a retired type's criteria would
 * exist with nothing on screen able to reach them.
 *
 * The page owns the writes; this component collects and reports. Same division
 * `[key].vue` keeps with `CatalogueRowModal`.
 */
import type { CatalogueRow } from '../types/catalogue-admin'
import type { AssessmentCriterion } from '../types/assessment-criteria'
import { toButtonColor } from '~~/layers/shared/utils/button-color'

const props = withDefaults(defineProps<{
  /** Every partner type, retired included, in the admin route's order. */
  partnerTypes: CatalogueRow[]
  /** Every criterion across every type. */
  criteria: AssessmentCriterion[]
  loading?: boolean
  canManage?: boolean
  /** Retired criteria are hidden until the page's toggle says otherwise. */
  showRetired?: boolean
}>(), {
  loading: false,
  canManage: false,
  showRetired: false,
})

const emit = defineEmits<{
  add: [partnerType: CatalogueRow]
  edit: [criterion: AssessmentCriterion]
  setActive: [criterion: AssessmentCriterion, isActive: boolean]
  /** The TYPE's own curation, which this surface owns as much as the criteria. */
  editType: [partnerType: CatalogueRow]
  setTypeActive: [partnerType: CatalogueRow, isActive: boolean]
}>()

interface TypePanel {
  type: CatalogueRow
  /** What renders — retired criteria only when the toggle asks for them. */
  visible: AssessmentCriterion[]
  /** Every criterion of this type, so the count does not lie when some are hidden. */
  total: number
  activeCount: number
}

/**
 * The LEFT JOIN. Types first, criteria grouped onto them — a type with none gets
 * an empty panel rather than being absent.
 */
const panels = computed<TypePanel[]>(() =>
  props.partnerTypes.map((type) => {
    const mine = props.criteria.filter((c) => c.partnerTypeId === type.id)
    return {
      type,
      visible: props.showRetired ? mine : mine.filter((c) => c.isActive),
      total: mine.length,
      activeCount: mine.filter((c) => c.isActive).length,
    }
  }),
)

/** UAccordion's items: one per type, keyed by the type id, carrying its panel. */
const accordionItems = computed(() =>
  panels.value.map((panel) => ({ value: panel.type.id, label: panel.type.name, panel })),
)

/**
 * The count in a panel header describes the ACTIVE criteria, and says so when
 * some are retired. "3 criteria" over a list showing five would read as a defect
 * in whichever number the reader trusted less.
 */
function countLabel(panel: TypePanel): string {
  const retired = panel.total - panel.activeCount
  if (!panel.total) return 'No criteria'
  const base = panel.activeCount === 1 ? '1 criterion' : `${panel.activeCount} criteria`
  return retired ? `${base} · ${retired} retired` : base
}
</script>

<template>
  <div v-if="loading" class="space-y-2">
    <USkeleton v-for="n in 4" :key="n" class="h-12" />
  </div>

  <AppEmptyState
    v-else-if="!panels.length"
    compact
    icon="i-lucide-building-2"
    title="No partner types yet"
    subtitle="Assessment criteria hang off partner types. Add a partner type first, and it will appear here ready for its criteria."
  />

  <!-- `:unmount-on-hide="false"`: a collapsed panel keeps its criteria in the
       DOM, hidden, as the accordion did before; the label slot is widened so
       the count and the type controls sit at the header's right edge. -->
  <UAccordion
    v-else
    type="multiple"
    :items="accordionItems"
    :unmount-on-hide="false"
    :ui="{ label: 'flex-1 min-w-0' }"
  >
    <template #default="{ item }">
      <span class="flex min-w-0 flex-1 items-center gap-2.5 pr-3">
        <span class="min-w-0 truncate text-[13px] font-semibold" :class="item.panel.type.isActive ? '' : 'text-surface-400'">
          {{ item.panel.type.name }}
        </span>
        <!-- A retired TYPE still holds criteria, and they still need curating.
               Marked rather than hidden, for the same reason a retired row is. -->
        <AppStatusChip v-if="!item.panel.type.isActive" tone="neutral" label="Retired" />
        <span class="ml-auto shrink-0 text-2xs text-surface-400">{{ countLabel(item.panel) }}</span>

        <!--
            The TYPE's controls, in the header rather than inside the panel: they
            act on the thing the header names, and burying them one expand deeper
            would hide the rename behind the criteria it has nothing to do with.

            `.stop` because the header is the accordion's toggle — without it,
            renaming a type would also collapse the panel underneath the dialog.
          -->
        <span v-if="canManage" class="flex shrink-0 items-center gap-0.5" @click.stop>
          <UTooltip text="Rename type" :content="{ side: 'top' }">
            <UButton
              icon="i-lucide-pencil"
              color="neutral"
              variant="ghost"
              square
              aria-label="Rename Type"
              @click="emit('editType', item.panel.type)"
            />
          </UTooltip>
          <UTooltip :text="item.panel.type.isActive ? 'Retire type' : 'Restore type'" :content="{ side: 'top' }">
            <UButton
              :icon="item.panel.type.isActive ? 'i-lucide-eye-off' : 'i-lucide-undo-2'"
              color="neutral"
              variant="ghost"
              square
              :aria-label="item.panel.type.isActive ? 'Retire type' : 'Restore type'"
              @click="emit('setTypeActive', item.panel.type, !item.panel.type.isActive)"
            />
          </UTooltip>
        </span>
      </span>
    </template>

    <template #body="{ item }">
      <!-- A type with no criteria is why this accordion is built from the
             types: it is precisely the panel someone opened the screen to fill. -->
      <p v-if="!item.panel.total" class="mb-3 text-[13px] text-surface-500 dark:text-surface-400">
        No criteria yet for {{ item.panel.type.name }}.
      </p>

      <p v-else-if="!item.panel.visible.length" class="mb-3 text-[13px] text-surface-500 dark:text-surface-400">
        Every criterion here is retired. Turn on retired rows to see them.
      </p>

      <ul v-else class="mb-3 divide-y divide-surface-200 dark:divide-surface-700">
        <li
          v-for="criterion in item.panel.visible"
          :key="criterion.id"
          class="flex items-center gap-3 py-2"
        >
          <span
            class="min-w-0 flex-1 truncate text-[13px]"
            :class="criterion.isActive
              ? 'text-surface-700 dark:text-surface-200'
              : 'text-surface-400 line-through decoration-surface-300'"
          >
            {{ criterion.name }}
          </span>

          <AppStatusChip v-if="!criterion.isActive" tone="neutral" label="Retired" />

          <template v-if="canManage">
            <UButton
              color="neutral"
              variant="ghost"
              label="Rename"
              @click="emit('edit', criterion)"
            />
            <!-- Retire and Restore, never Delete: the contract has no delete,
                   and the criterion stays on every assessment already using it. -->
            <UButton
              :label="criterion.isActive ? 'Retire' : 'Restore'"
              :color="toButtonColor(criterion.isActive ? 'danger' : 'secondary')"
              variant="ghost"
              @click="emit('setActive', criterion, !criterion.isActive)"
            />
          </template>
        </li>
      </ul>

      <UButton
        v-if="canManage"
        color="neutral"
        variant="outline"
        :label="item.panel.total ? 'Add Criteria' : 'Add the First Criterion'"
        icon="i-lucide-plus"
        @click="emit('add', item.panel.type)"
      />
    </template>
  </UAccordion>
</template>
