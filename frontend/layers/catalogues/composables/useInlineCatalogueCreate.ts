import { curatedByKey } from '../constants/catalogue-registry'
import { CATALOGUE_ROUTES } from '../constants/catalogue-routes'
import type { CatalogueRow } from '../types/catalogue-admin'
import { fullReplaceBody } from '../utils/full-replace-body'
import { INLINE_WRITE, useInlineCreate } from './useInlineCreate'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

/**
 * The catalogues a form field may add a row to from the field itself.
 *
 * NOT every curated catalogue. Country, campaign type and currency carry a required three-letter code that cannot be
 * derived from what was typed (and currency is unique by code, not name); city is parented under a country and gets
 * its own picker. Those are created in System Settings only — decided 2026-11-30.
 */
export type InlineCreatableKey =
  | 'tag'
  | 'taskType'
  | 'documentType'
  | 'projectType'
  | 'partnerType'
  | 'redFlag'
  | 'language'
  | 'programArea'

const INLINE_CREATABLE: readonly string[] = [
  'tag', 'taskType', 'documentType', 'projectType', 'partnerType', 'redFlag', 'language', 'programArea',
] satisfies InlineCreatableKey[]

/**
 * Creates a row of a name-only catalogue from the field that uses it, and returns its id, without leaving the form.
 *
 * The flow — never a duplicate, ask before restoring a retired row, never touch the caller's model — is
 * `useInlineCreate`'s; this binds it to the catalogue directory in the store and the flat catalogue routes.
 *
 * @param noun Lower-case name for one row ("tag", "task type"), used in messages.
 */
export function useInlineCatalogueCreate(catalogue: InlineCreatableKey, noun: string) {
  const entry = curatedByKey(catalogue)
  // The type already excludes these; the throw guards a caller holding a widened `CatalogueKey`.
  if (!entry || !INLINE_CREATABLE.includes(catalogue)) {
    throw new Error(`"${catalogue}" cannot be created inline`)
  }
  const route = entry.route

  const cat = useCataloguesStore()
  const { hasPermission } = useMyAccess()

  return useInlineCreate({
    noun,
    nameMax: entry.nameMax,
    canCreate: computed(() => hasPermission(srmPerm('catalogues', 'manage'))),
    active: () => cat.options(catalogue),
    post: name => useApi().post(CATALOGUE_ROUTES.create(route), [{ name }], INLINE_WRITE),
    // `ensureLoaded({ force })`, never `invalidate`: that would empty every picker of this catalogue for the length
    // of the request, and for good if it failed.
    refetch: () => cat.ensureLoaded([catalogue], { force: true }),
    listAll: () => useApi().get<CatalogueRow[]>(CATALOGUE_ROUTES.list(route), undefined, INLINE_WRITE),
    restore: row => useApi().put(
      CATALOGUE_ROUTES.update(route, row.id),
      fullReplaceBody(row, true) as unknown as Record<string, unknown>,
      INLINE_WRITE,
    ),
  })
}
