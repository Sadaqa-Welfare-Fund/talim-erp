/**
 * A criterion a partner of a given type is evaluated on — "Communication",
 * "Distribution". Parented under partner type, and outside the directory
 * entirely — criteria are never picked from a dropdown, only read against one
 * partner type. Cities are the parented catalogue that IS in the directory.
 *
 * IT BELONGS TO EXACTLY ONE PARTNER TYPE and cannot move between them. That is
 * the only structural difference from the other eleven, and everything awkward
 * about this catalogue follows from it:
 *
 *   • NAMES ARE UNIQUE PER PARENT, not per catalogue. "Communication" under NGO
 *     and "Communication" under Government Agency are two independent rows, both
 *     accepted; a second "Communication" under NGO is refused. A duplicate check
 *     that ignores the parent refuses what the server accepts.
 *
 *   • THE ROUTES ARE ASYMMETRIC — creating addresses the parent, everything else
 *     addresses the row. See `ASSESSMENT_CRITERIA_ROUTES`.
 *
 *   • NO `partnerTypeName` COMES BACK. The screen already holds the partner
 *     types it drew the accordion from, and resolves the name there. A name
 *     denormalised onto every row would be a second copy to keep in step with
 *     the first.
 *
 * NOT IN THE DIRECTORY. `GET /api/srm/catalogues` does not carry this catalogue,
 * so nothing in the app caches it and there is no cached copy for a write here
 * to invalidate — unlike every other catalogue, where forgetting that leaves a
 * retired row on a form until the page reloads.
 */
export interface AssessmentCriterion {
  /** A GUID as a string. Sent back exactly as received. */
  id: string
  /** The partner type this criterion belongs to. Fixed at creation. */
  partnerTypeId: string
  name: string

  /**
   * FALSE MEANS RETIRED, not deleted. There is no delete on this catalogue
   * either: the criterion stops being offered on new assessments and stays on
   * every assessment that already used it.
   */
  isActive: boolean

  createdOnUtc: string
  createdBy: string | null
  lastModifiedOnUtc: string | null
  lastModifiedBy: string | null
}

/**
 * One row of the `POST` body. The endpoint takes an ARRAY of these — adding one
 * criterion is an array of one.
 *
 * NO `partnerTypeId`: it comes from the path. Putting it in the body as well
 * would let the two disagree and give the server two answers to choose between.
 *
 * The call answers `201` with no body whether it inserted three rows or none, so
 * what happened is established by comparison — see `CreateOutcome`.
 */
export interface CreateAssessmentCriterion {
  name: string
}

/**
 * The `PUT` body — a FULL REPLACEMENT, which is why `name` is required even when
 * the only thing changing is `isActive`. Retiring a criterion by sending
 * `isActive` alone would clear its name.
 */
export interface UpdateAssessmentCriterion {
  name: string
  isActive: boolean
}
