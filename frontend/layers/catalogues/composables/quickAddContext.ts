import type { InjectionKey } from 'vue'

/**
 * What `CatalogueQuickAdd` hands the `CatalogueQuickAddEmpty` inside its field's menu.
 *
 * INJECTED, not passed through slot props, because the empty state sits in the menu's `#empty` slot — inside the
 * popover — and `inject` follows the component tree, not the teleported DOM.
 */
export interface QuickAddContext {
  /** Lower-case plural label, for "No countries found". */
  label: string
  canAdd: Readonly<Ref<boolean>>
  /** Opens the dialog, its first name seeded with what the field had typed. */
  add: (search: string) => void
}

export const QUICK_ADD_KEY: InjectionKey<QuickAddContext> = Symbol('catalogueQuickAdd')
