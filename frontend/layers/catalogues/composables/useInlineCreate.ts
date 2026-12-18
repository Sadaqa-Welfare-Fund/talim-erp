import type { ComputedRef } from 'vue'
import type { CatalogueRow } from '../types/catalogue-admin'
import { canonical, nameKey } from '../utils/catalogue-name'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

/**
 * Every call is SOFT with the generic toast off: a 403 here is a grant revoked while a form is open, and the
 * default policy would navigate to `/no-access` and destroy the draft. The error is reported under the field.
 */
export const INLINE_WRITE = { forbidden: 'soft', toast: false } as const

const isForbidden = (e: unknown) => (e as { statusCode?: number, status?: number } | null)?.statusCode === 403
  || (e as { status?: number } | null)?.status === 403

/** Where a catalogue's rows live and how to write them — the part that differs between a flat catalogue and city. */
export interface InlineCreateSource {
  /** Lower-case name for one row ("tag", "city"), used in messages. */
  noun: string
  nameMax: number
  /** Whether "Create" may be offered at all: the permission, plus whatever else the source needs (city: a country). */
  canCreate: ComputedRef<boolean>
  /** The ACTIVE rows the field offers right now. */
  active: () => readonly { id: string, name: string }[]
  /** POST one canonical name. Answers 201 with no body, and silently skips a name that already exists. */
  post: (name: string) => Promise<unknown>
  /** Reload `active` after a write. */
  refetch: () => Promise<unknown>
  /** The admin list, retired rows included — read only when a POST was skipped. */
  listAll: () => Promise<CatalogueRow[]>
  /** Reactivate a retired row (full-replace PUT). */
  restore: (row: CatalogueRow) => Promise<unknown>
  /**
   * True once the answer no longer belongs to the field — city: the country changed while the create ran. The flow
   * then stops silently: the new row belongs to the old parent, and selecting it under the new one would be refused.
   */
  stale?: () => boolean
}

/**
 * Creates a row from the field that uses it, and returns its id, without leaving the form. Shared by the flat
 * catalogues (`useInlineCatalogueCreate`) and the per-country city list (`CityPicker`), so the two cannot drift.
 *
 * GATED by the source's `canCreate` — `srm:catalogues.manage`, the permission the create endpoints enforce. The
 * backend compares permissions as exact strings, so `manage` does NOT grant `read` — the restore path checks `read`
 * on its own rather than trusting `useSrmAccess().canRead`, which treats manage as implying read.
 *
 * NEVER A DUPLICATE, matched on `nameKey` (canonical spacing, case-insensitive):
 *   1. An ACTIVE row of that name is offered → its id; nothing is sent.
 *   2. Otherwise the canonical name is POSTed and the rows refetched. Found → its id. A POST that failed but left the
 *      row behind (a concurrent create, which the backend answers with a 500) counts as found.
 *   3. Not found after a 201 means the backend SKIPPED the name: the create handlers silently skip names that
 *      already exist, retired rows included, and never answer 409. So a retired row holds it. With `read`, the admin
 *      list names it and the user is ASKED before it is restored — restoring undoes an administrator's retire, so it
 *      is never silent. Without `read`, or when the list cannot be read, the user is sent to System Settings.
 *
 * Common case: 2 requests (POST + refetch). The admin list is read only on the rare skip.
 *
 * `create` never touches the caller's model: it returns the id (or null) and the field decides append vs replace.
 */
export function useInlineCreate(source: InlineCreateSource) {
  const { noun, nameMax, canCreate } = source
  const { hasPermission } = useMyAccess()

  const creating = ref(false)
  const error = ref('')
  const label = noun.charAt(0).toUpperCase() + noun.slice(1)
  const stale = () => source.stale?.() ?? false

  function findActive(name: string) {
    const target = nameKey(name)
    return source.active().find((row) => nameKey(row.name) === target)
  }

  /** Whether the field should offer "Create" for what was typed. */
  function offersCreate(term: string): boolean {
    return canCreate.value && !creating.value && term.trim() !== '' && !findActive(term)
  }

  function askToRestore(row: CatalogueRow): Promise<boolean> {
    return new Promise((resolve) => {
      let settled = false
      const settle = (value: boolean) => {
        if (settled) return
        settled = true
        resolve(value)
      }
      useAppConfirm().require({
        header: `Restore "${row.name}"?`,
        message: `"${row.name}" was retired by an administrator. Restore it so it is offered again, and use it here?`,
        acceptLabel: 'Restore',
        rejectLabel: 'Cancel',
        rejectProps: { severity: 'secondary', text: true },
        accept: () => settle(true),
        // Every close ends here — Cancel, Escape, the overlay — and after an accept it is a no-op.
        onHide: () => settle(false),
      })
    })
  }

  /** Step 3: the POST was skipped. Find the retired row and, on confirmation, restore it. */
  async function restoreSkipped(name: string): Promise<string | null> {
    const sendToSettings = `A ${noun} named "${name}" already exists but is retired. Restore it in System Settings.`
    if (!hasPermission(srmPerm('catalogues', 'read'))) {
      error.value = sendToSettings
      return null
    }
    let retired: CatalogueRow | undefined
    try {
      const rows = await source.listAll()
      const target = nameKey(name)
      retired = rows.find((row) => !row.isActive && nameKey(row.name) === target)
    }
    catch {
      error.value = sendToSettings
      return null
    }
    if (stale()) return null
    if (!retired) {
      error.value = `"${name}" could not be added. Reopen the form and try again.`
      return null
    }

    if (!(await askToRestore(retired))) return null
    if (stale()) return null

    try {
      await source.restore(retired)
    }
    catch (e) {
      error.value = isForbidden(e)
        ? `You no longer have permission to restore a ${noun}.`
        : `Could not restore the ${noun} "${retired.name}".`
      return null
    }
    if (stale()) return null
    await source.refetch()
    if (stale()) return null
    const restored = findActive(retired.name)
    if (!restored) {
      error.value = `"${retired.name}" was restored but could not be loaded. Reopen the form to pick it.`
      return null
    }
    useAppToast().info(`${label} restored`, `"${retired.name}" was retired and is active again.`)
    return restored.id
  }

  async function create(term: string): Promise<string | null> {
    // Double-Enter guard: a second create while one is in flight would race the first's existence check, and the
    // loser hits the unique index — a 500 on this backend.
    if (!canCreate.value || creating.value) return null
    const name = canonical(term)
    error.value = ''
    if (!name) return null
    if (name.length > nameMax) {
      error.value = `A ${noun} name can be at most ${nameMax} characters.`
      return null
    }

    const existing = findActive(name)
    if (existing) return existing.id

    creating.value = true
    try {
      let failure: unknown = null
      try {
        await source.post(name)
      }
      catch (e) {
        failure = e
      }
      if (stale()) return null

      await source.refetch()
      if (stale()) return null
      const found = findActive(name)
      if (found) return found.id

      if (failure) {
        error.value = isForbidden(failure)
          ? `You no longer have permission to add a ${noun}.`
          : `Could not create the ${noun} "${name}".`
        return null
      }
      return await restoreSkipped(name)
    }
    finally {
      creating.value = false
    }
  }

  return { canCreate, creating, error, offersCreate, create }
}
