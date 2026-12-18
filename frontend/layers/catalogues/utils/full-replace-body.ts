import type { CatalogueRow, UpdateCatalogueRow } from '../types/catalogue-admin'

/**
 * The body that retires or restores a catalogue row: every editable field sent back unchanged, `isActive` set.
 *
 * WHY "EVERY FIELD". The update endpoint is a full replace — a body with only `isActive` would clear the name, and
 * one without `description` would clear the description. So the row is read from the ADMIN list (the directory row
 * carries neither `description` nor `isActive`) and echoed back.
 *
 * Shared by the System Settings screen (`useCatalogueAdminStore.setActive`) and the inline-create field's restore,
 * so the two cannot drift on what "unchanged" means.
 */
export function fullReplaceBody(row: CatalogueRow, isActive: boolean): UpdateCatalogueRow {
  return {
    name: row.name,
    isActive,
    ...(row.description !== undefined ? { description: row.description } : {}),
    ...(row.code ? { code: row.code } : {}),
  }
}
