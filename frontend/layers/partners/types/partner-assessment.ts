/**
 * What a partner scores, and every judgement that adds up to it.
 *
 * TWO PREFIXES, ONE FEATURE, and it is not a typo. The criteria CATALOGUE lives
 * under `/api/srm/catalogues/…` behind `srm:catalogues.*`; everything here lives
 * under `/api/partners/…` behind `srm:partners.*`. The split is the point: an
 * assessor holds partner permissions and need not hold catalogue ones, so the
 * score endpoint returns the criteria TOGETHER WITH the scores and this screen
 * never calls the catalogue. See `layers/catalogues/types/assessment-criteria.ts`
 * for the other half, which the curation screen reads and this one does not.
 *
 * APPEND-ONLY. A rating is recorded, never edited — there is no `PUT`. A
 * correction is a retraction followed by a new rating, which is what keeps an
 * average over the history reproducible.
 *
 * READS CARRY NAMES, WRITES CARRY IDS. Every reference here comes back as
 * `{ id, name }` and goes out as a bare id — the same asymmetry `Contact` keeps
 * between `partner` and `partnerId`, and `Campaign` between `manager` and
 * `managerUserId`. Never send the object back.
 */

import type { CatalogueItem } from '~~/layers/shared/types/catalogue'
import type { UserRef } from '~~/layers/identity/types/access'

/** The 1–5 band the API accepts. Nothing outside it is a score, including 0. */
export const RATING_MIN = 1
export const RATING_MAX = 5

/**
 * At or below this, a comment is REQUIRED — the server refuses the write
 * otherwise (`400` on `Comment`). Above it the comment is optional.
 *
 * A number rather than a literal in the form: the rule appears in the validation,
 * in the hint the user reads, and in the tests, and three copies would be three
 * chances to disagree about what "low" means.
 */
export const COMMENT_REQUIRED_AT_OR_BELOW = 2

/** Server-side cap on a comment. Enforced here so the counter can show it. */
export const RATING_COMMENT_MAX = 2000

/**
 * One criterion as it appears on a partner's score — the catalogue row and this
 * partner's standing on it, in one object.
 */
export interface PartnerAssessmentCriterionScore {
  /**
   * The catalogue row, named — so the screen needs no catalogue call.
   *
   * NESTED rather than flattened to `assessmentCriterionId` + `name`, because
   * every OTHER field on this object describes the partner's STANDING on the
   * criterion rather than the criterion itself. `averageScore` beside a bare
   * `name` reads as a property of the catalogue row; beside `criterion` it
   * plainly is not.
   *
   * `code` is null for every assessment criterion — they have none — but the
   * shape is the shared catalogue reference, as `partnerType` and `riskLevel`
   * already are on the partner itself.
   */
  criterion: CatalogueItem

  /**
   * TRUE EXACTLY WHEN A RATING WOULD BE ACCEPTED — the criterion is active AND
   * belongs to this partner's current type.
   *
   * It collapses two different situations and offers no way to tell them apart:
   * a criterion RETIRED from the catalogue, and a criterion of a partner type
   * this partner has SINCE LEFT. Both stop being rateable, both keep counting.
   * Do not infer the reason from `isActive` — it is not on this model, and it
   * would be wrong for the second case anyway.
   */
  isRatable: boolean

  /**
   * The mean of EVERY live rating for this criterion, however old — a track
   * record, not a current reading. `null` means nobody has rated it, and is not
   * a zero: 0 is outside the 1–5 range the API accepts, so a rating could never
   * have produced it.
   */
  averageScore: number | null

  /**
   * How many live ratings the average rests on. Always shown beside it — 4.5
   * from one rating and 4.5 from twenty are different claims about a partner.
   */
  ratingCount: number
}

/**
 * `GET /api/partners/{id}/assessment-score` — the whole assessment tab in one
 * response.
 *
 * `criteria` IS A UNION: the active criteria of the partner's current type, PLUS
 * every criterion that has ratings for this partner. So a partner keeps the
 * averages of criteria since retired, and of criteria belonging to a type it has
 * left — both marked unrateable, both still counting.
 *
 * One response drives the score panel AND the rating form, so neither needs a
 * second call. It no longer has to arrive before the history: a rating names its
 * own criterion now.
 */
export interface PartnerAssessmentScore {
  partnerId: string

  /**
   * The mean of the criterion means — MACRO, not micro. Ten ratings of 5 on one
   * criterion and one rating of 1 on another give 3.00, not 4.64: a criterion
   * weighs the same however often it was used.
   *
   * `null`, NEVER 0, when nothing has been rated. Render it as "not assessed";
   * a zero in a score position claims somebody gave one.
   *
   * A criterion with no ratings is absent from the arithmetic — not a zero, and
   * not an enlarged divisor. That is why adding a criterion to a partner type
   * never lowers anybody's score.
   */
  overallScore: number | null

  /**
   * How many criteria carry at least one live rating. Shown against the number
   * of criteria listed, so a figure computed from two of five is not read as a
   * figure about five.
   */
  ratedCriterionCount: number

  criteria: PartnerAssessmentCriterionScore[]
}

/**
 * One recorded judgement, from `GET`/`POST` on a partner's assessment ratings.
 * Both return the same row.
 *
 * SELF-DESCRIBING: the criterion and the author arrive NAMED, so a history row
 * renders from itself. It once carried bare ids and the screen joined the names
 * off the score's criteria — a join that worked, and that nothing needs now.
 */
export interface PartnerAssessmentRating {
  id: string
  /** Bare by design — every route returning a rating already scoped the partner. */
  partnerId: string

  /** The criterion judged, named. Sent back on a write as `assessmentCriterionId`. */
  criterion: CatalogueItem
  /** 1–5. */
  score: number
  /** Present when the author wrote one; required of them at 2 and below. */
  comment: string | null

  /**
   * WHO RECORDED IT — the domain field, and the only user who may retract it.
   * `id` is the LOCAL user id, so it compares directly against `useMyAccess().id`.
   *
   * NOT `createdBy`, which sits below and is the audit column an interceptor
   * stamps. The two normally name the same person for different reasons, and
   * only this one decides anything.
   *
   * The name DEGRADES TO THE IDENTIFIER when the local user mirror has never
   * seen the user — documented behaviour, not a failure. Render it as it comes;
   * there is nothing better to put there and nothing to resolve it against.
   */
  ratedBy: UserRef

  createdOnUtc: string
  createdBy: string | null
  lastModifiedOnUtc: string | null
  lastModifiedBy: string | null
}

/**
 * ONE rating inside a submission. Three fields, and the two that are ABSENT
 * matter as much:
 *
 *   `partnerId` — it is the route. In the body as well, the two could disagree.
 *   the author   — resolved from the token. A field naming somebody else is
 *                  ignored, not honoured, so there is nothing to send.
 *
 * Never sent on its own — see `CreatePartnerAssessmentRatings` below.
 */
export interface CreatePartnerAssessmentRating {
  assessmentCriterionId: string
  /** Integer, 1–5 inclusive. */
  score: number
  /**
   * REQUIRED at score ≤ 2, optional above. Blank is sent as `null` rather than
   * as an empty string — the server stores it as absent either way, and `""`
   * would claim the author wrote nothing on purpose.
   */
  comment?: string | null
}

/**
 * The `POST` body — a BATCH, always.
 *
 * ⚠ A SINGLE RATING IS AN ARRAY OF ONE, not a bare object. The endpoint used to
 * take `{ assessmentCriterionId, score, comment }` at the top level and answer
 * with one rating; it now takes `{ ratings: [...] }` and answers with an array
 * in submitted order. The old shape is what a reader reaches for, and it is
 * refused.
 *
 * ONE TRANSACTION. An invalid entry rejects the WHOLE submission and writes
 * nothing — including the entries that were fine. That is what makes the form's
 * validation load-bearing rather than a courtesy: a refusal does not cost one
 * rating, it costs everything the reviewer entered.
 *
 * Two refusals cannot be reached from a form that renders one row per criterion
 * and a five-way control: a repeated `assessmentCriterionId` in the same
 * submission, and a score outside 1–5. The other two — an empty array, and a
 * missing comment at a low score — are the form's to prevent.
 */
export interface CreatePartnerAssessmentRatings {
  /** At least one. An empty array is refused. */
  ratings: CreatePartnerAssessmentRating[]
}

/**
 * The paged envelope for a partner's ratings.
 *
 * `page`, NOT `pageNumber` — matching `PartnersPage`, `NotePage` and their nine
 * siblings, and matching the request's own `pageNumber` asymmetrically, which is
 * the convention every list in this app already carries.
 *
 * The contract opens NO exception for ratings: every list endpoint returns
 * `page`, and an earlier note here claimed a divergence that the written
 * contract does not contain. It was read off a live response at a time when the
 * API map said otherwise, and the map has since caught up.
 *
 * NOTHING READS IT ALL THE SAME. `usePartnerAssessmentStore` already knows which
 * page it asked for and takes back only `totalCount` and `totalPages` — which is
 * why the divergence never reached the paginator. Declared because it is on the
 * wire, depended on by nothing.
 */
export interface PartnerAssessmentRatingsPage {
  items: PartnerAssessmentRating[]
  /** See above — declared, not consumed. */
  page: number
  pageSize: number
  /** Describes the FILTER, not the page. */
  totalCount: number
  totalPages: number
}
