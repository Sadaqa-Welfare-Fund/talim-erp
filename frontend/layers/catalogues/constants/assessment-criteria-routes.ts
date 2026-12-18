/**
 * Assessment criteria routes — the one catalogue whose rows hang off another
 * catalogue's row.
 *
 * ITS ROUTES ARE ASYMMETRIC, and that asymmetry is the contract's rather than a
 * quirk to smooth over: CREATING addresses the PARENT, because a criterion
 * cannot exist without a partner type and the id belongs in the path rather than
 * in a body that would let the two disagree. Reading, fetching one and updating
 * address the ROW, which resolves on its own id.
 *
 * That is why this table exists at all instead of another entry in
 * `CATALOGUE_ROUTES`: that one builds four routes from ONE segment, which cannot
 * express a create that lives under a different path from the rest.
 *
 * Everything else is the dialect the other eleven speak — array body on create,
 * `201` with no body, `PUT` as a full replacement, and NO DELETE. Retiring a
 * criterion is `update` with `isActive: false`.
 */
export const ASSESSMENT_CRITERIA_ROUTES = {
  /**
   * Add criteria to ONE partner type. Body is an ARRAY at the top level with no
   * envelope, and carries only names: the parent comes from the path.
   *
   * Answers `201` with no body whether it inserted every row or none — a name
   * already present under THIS partner type is skipped silently. What actually
   * happened is established by the store's before/after diff.
   */
  create: (partnerTypeId: string) =>
    `/api/srm/catalogues/partner-types/${partnerTypeId}/assessment-criteria`,

  /**
   * Every criterion across every partner type, ordered by name, unpaged.
   *
   * Takes `partnerTypeId` and `activeOnly`, and the admin screen passes NEITHER:
   * it draws one accordion over all the types at once, and the retired rows are
   * what it exists to reach.
   */
  list: '/api/srm/catalogues/assessment-criteria',

  /** One criterion by its own id — flat, since the row resolves without its parent. */
  get: (id: string) => `/api/srm/catalogues/assessment-criteria/${id}`,

  /**
   * Replace every editable field. Also how a criterion is retired and restored,
   * which is why the name rides along on every call.
   */
  update: (id: string) => `/api/srm/catalogues/assessment-criteria/${id}`,
} as const
