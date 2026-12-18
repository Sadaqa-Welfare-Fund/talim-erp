/**
 * Assessment routes — the ASSESSOR's half of the feature, all of it under
 * `/api/partners` and all of it behind `srm:partners.*`.
 *
 * The criteria catalogue lives elsewhere, under `/api/srm/catalogues/…` behind
 * `srm:catalogues.*` (`layers/catalogues/constants/assessment-criteria-routes.ts`).
 * Nothing here calls it, and nothing here should: `score` returns the criteria
 * together with the figures precisely so that rating a partner needs no
 * catalogue grant.
 *
 * `useApi()` prefixes `/api/proxy`, so `score(id)` resolves to
 * `${gateway}/api/partners/${id}/assessment-score`.
 */
export const PARTNER_ASSESSMENT_ROUTES = {
  /**
   * The whole tab in one call: the overall figure, every criterion, each one's
   * average and rating count, and whether it can still be rated. Takes no
   * parameters beyond the path id.
   *
   * Recomputed live on every read, and recomputed again inside the transaction
   * of each write — so after a `create` or `retract` the new figure is already
   * available and this is simply called again.
   */
  score: (partnerId: string) => `/api/partners/${partnerId}/assessment-score`,

  /**
   * A partner's recorded ratings, newest first, paged. Takes `criterionId` —
   * the SHORT name — plus `pageNumber` and `pageSize`. Retracted ratings are
   * absent.
   */
  ratings: (partnerId: string) => `/api/partners/${partnerId}/assessment-ratings`,

  /**
   * Record a SUBMISSION. Same path as the list; the body is
   * `{ ratings: [ … ] }`, at least one entry, written in ONE transaction.
   *
   * Answers `201` with a bare ARRAY of the created ratings, in submitted order.
   *
   * It took one criterion per request and a single object in reply until the
   * endpoint became a batch. A single rating is now an array of one, and the
   * old shape is refused.
   */
  createRating: (partnerId: string) => `/api/partners/${partnerId}/assessment-ratings`,

  /**
   * Retract one — FLAT, with no partner in the path.
   *
   * A rating's id is globally unique, so repeating the partner would only create
   * a second place for the path and the record to disagree. Author-only: anyone
   * else gets `403`, and an already-retracted rating is `404`, because a
   * retracted rating does not exist as far as any read is concerned.
   */
  retractRating: (ratingId: string) => `/api/assessment-ratings/${ratingId}`,
} as const
