/**
 * Partner domain types, matching the live SRM API wire.
 *
 * READ (list + `GET /api/partners/{id}`) is self-describing: every catalogue
 * reference is a `{ id, name }` object (`CatalogueRef`, aliased to the shared
 * `CatalogueItem`), so pages render `.name` directly and never resolve ids.
 *
 * WRITE (`POST /api/partners`) is flat: entity catalogues submit as GUID id
 * fields (`partnerTypeId`, `countryIds`, …), enum catalogues as bare codes
 * (`riskLevel`, `status`) — `riskLevel` on READ only; it is derived and no write
 * accepts it. `bankAccounts[].currency` is a free ISO string, not
 * the currency catalogue.
 */

import type { CatalogueItem } from '~~/layers/shared/types/catalogue'
import type { ModuleStatistics, StatusBucket } from '~~/layers/shared/types/statistics'
import type { Contact } from '~~/layers/contacts/types/contact'
import type { UserRef } from '~~/layers/identity/types/access'

/** A catalogue reference on read: `{ id, name }`. */
export type CatalogueRef = CatalogueItem

/**
 * The partner's DESIGNATED primary contact, embedded on the detail read model.
 *
 * Same shape as a list `Contact` minus `partner` — the back-reference is
 * redundant inside the partner we are already reading. Typed as an `Omit` so it
 * tracks the contact read model instead of drifting from a hand-copy.
 *
 * NOTE this is the partner's designation of ONE contact, which is NOT the same
 * as a contact whose `contactType` is `Primary` (a category several contacts may
 * share). The two can disagree.
 */
export type PrimaryContact = Omit<Contact, 'partner'>

/** Enum codes still constrained where the UI branches on them. */
export type PartnerStatusCode = 'Draft' | 'Active' | 'Suspended' | 'Archived'

/**
 * `GET /api/partners/statistics` — the portfolio counts behind the stats strip
 * and the breakdown. No parameters; see `ModuleStatistics` for the shared rules
 * and for what the `by`/`with` prefixes mean.
 *
 * THREE FIGURES THAT LOOK LIKE EACH OTHER AND ARE NOT:
 *
 *   flagged  vs  sum(withRedFlag)
 *     The first counts PARTNERS holding at least one flag; the second counts
 *     PARTNER-FLAG PAIRS. Four partners with three flags spread over two of them
 *     give `flagged: 2` and a tally summing to 3. Neither derives from the other,
 *     and they coincide only by accident.
 *
 *   approvedForNewProjects  vs  byDueDiligenceStatus[Approved]
 *     Due diligence is the compliance state machine; approval for new projects
 *     is an operational gate with its own grant and revoke. A partner can be DD
 *     Approved and still barred, so the second number is normally the larger —
 *     the difference is revocations, not drift.
 *
 *   withOperatingCountry  vs  head office
 *     Countries here come from the partner-country link (where the partner
 *     WORKS), the same reference the list's `countryIds` filter uses. The head
 *     office country on the address is not published by this endpoint at all.
 */
export interface PartnerStatistics extends ModuleStatistics {
  /** Partners with ≥1 red flag, counted once each. `≤ total`. */
  flagged: number
  /** Partners whose MoU is signed. Complement is `total - mouSigned`. */
  mouSigned: number
  /** Partners the gate currently allows new projects for. `≤ total`. */
  approvedForNewProjects: number

  // ── Partitions: each partner in exactly one bucket, sum === total ──────────
  /** CLOSED — Draft, Active, Suspended, Archived; zeros included, enum order. */
  byStatus: StatusBucket[]
  /**
   * CLOSED — Unassessed, Low, Medium, High, Critical. `Unassessed` leads the
   * axis rather than trailing it: the level is derived from the assessment
   * score, so this bucket counts the partners nobody has rated, which is the
   * first thing a reader of a risk breakdown should meet.
   */
  byRiskLevel: StatusBucket[]
  /** CLOSED — NotStarted, InProgress, Approved, Rejected. */
  byDueDiligenceStatus: StatusBucket[]
  /**
   * OPEN — partner type catalogue: GUID ids, count-desc order, zero-count types
   * omitted, empty array in a fresh environment. A partition all the same, so it
   * still sums to `total` even though the client may only render the head of it.
   */
  byType: StatusBucket[]

  // ── Tallies: 0..N per partner, sum relates to NOTHING ─────────────────────
  /** OPEN — partners per red flag. Never divide a bucket by `total`. */
  withRedFlag: StatusBucket[]
  /** OPEN — partners per OPERATING country (the link, not the head office). */
  withOperatingCountry: StatusBucket[]
}

// ─────────────────────────────── Read models ───────────────────────────────

export interface Address {
  line1: string
  line2: string | null
  /**
   * A CATALOGUE REFERENCE, not a display string. Cities became a catalogue
   * parented under country; the `id` here is exactly what `addressCityId`
   * accepts back on a write.
   *
   * It was typed `string` for a while and nothing failed loudly — it rendered
   * `[object Object]` into two location lines and seeded the edit form with an
   * object, which then round-tripped to the server.
   */
  city: CatalogueRef
  state: string | null
  postalCode: string | null
  country: CatalogueRef
}

export interface BankAccount {
  accountNo: string
  accountName: string
  bankName: string
  branch: string | null
  address: string | null
  swiftCode: string | null
  iban: string | null
  /** Free ISO currency code (e.g. `KES`) — not the currency catalogue. */
  currency: string
  isOfficial: boolean
}

/** A program area with the role the partner was judged for. */
export interface ProgramAreaJudgement extends CatalogueRef {
  role: string
}

export interface PartnerListItem {
  id: string
  name: string
  address: Address | null
  partnerType: CatalogueRef
  status: CatalogueRef
  riskLevel: CatalogueRef
  /** With `mouSigned`, `approvedForNewProjects` and `status`, the steps the row's onboarding timeline draws. */
  dueDiligenceStatus: CatalogueRef
  mouSigned: boolean
  approvedForNewProjects: boolean

  /**
   * The partner's overall assessment figure — the same stored projection
   * `PartnerDetail` carries, and the same number the assessment endpoint
   * computes live as `overallScore`.
   *
   * `null` MEANS NOBODY HAS ASSESSED THIS PARTNER, and is not `0` — zero is
   * outside the 1–5 band a rating can carry, so it could only ever be a
   * rendering mistake. It is not an em dash either: every other column in the
   * list uses `—` for a value that is unknown, and this one is not unknown, it
   * is absent. The two read differently and only one of them is true here.
   */
  assessmentScore: number | null

  createdOnUtc: string
}

/**
 * The two orders `GET /api/partners` accepts. A UNION rather than `string`, and
 * that is load-bearing: an unrecognised `sortBy` FALLS BACK to the default
 * WITHOUT ERRORING, so a mistyped literal would ship as a control that appears
 * to work and silently does nothing. The union turns that into a compile error.
 */
export type PartnerSortBy = 'name' | 'assessmentScore'

export type SortDirection = 'asc' | 'desc'

/**
 * Paged envelope shaped EXACTLY as `GET /api/partners` returns it — `page` (not
 * `pageNumber`), no `hasPreviousPage`/`hasNextPage`.
 */
export interface PartnersPage {
  items: PartnerListItem[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/**
 * Every query parameter `GET /api/partners` accepts. All filters optional; the
 * store strips empty values so a blank filter never reaches the wire.
 *
 * Multi-value semantics differ by field (backend contract): the catalogue id
 * arrays are AND (a partner must satisfy ALL listed values — two `countryIds`
 * intersect) EXCEPT `partnerTypeIds`, which is OR. `status`/`riskLevel` send the
 * enum NAME (`Active`, not a number).
 */
export interface PartnersListParams {
  pageNumber: number
  pageSize: number

  /**
   * ORDERING — a third axis, and neither of these is a filter. They narrow
   * nothing: a list ordered by score holds exactly the partners an unordered one
   * holds, which is why `hasActiveFilters` ignores them and why "Reset all
   * filters" leaves them alone.
   *
   * Absent means the endpoint's own default (name ascending). The store sends
   * nothing until the user chooses, so an untouched list keeps a clean query.
   *
   * UNRATED PARTNERS SORT LAST IN BOTH DIRECTIONS — absent is neither a low
   * score nor a high one. Never re-sort the received page to "fix" that.
   */
  sortBy?: PartnerSortBy
  sortDirection?: SortDirection

  search?: string
  status?: string
  riskLevel?: string
  mouSigned?: boolean
  /**
   * The new-projects gate. TYPED AND HYDRATABLE, WITH NO CONTROL: the endpoint
   * accepts it and a link may carry it, but the advanced popover offers no
   * filter for it. Making the type honest about the endpoint is cheap; adding
   * an eleventh control to that popover is a product decision nobody has made.
   */
  approvedForNewProjects?: boolean
  /** OR — partner matches any listed type. */
  partnerTypeIds?: string[]
  /** AND — partner operates in every listed country. */
  countryIds?: string[]
  /** AND. */
  languageIds?: string[]
  /** AND — areas the partner declares it serves. */
  servedProgramAreaIds?: string[]
  /** AND — areas we judged it for. */
  judgedProgramAreaIds?: string[]
  /** AND. */
  redFlagIds?: string[]
  /** AND — partner carries every listed tag. At most 50. */
  tagIds?: string[]
}

export interface PartnerDetail {
  id: string
  name: string
  website: string | null
  email: string | null
  phone: string | null
  address: Address | null
  partnerType: CatalogueRef
  status: CatalogueRef
  riskLevel: CatalogueRef
  dueDiligenceStatus: CatalogueRef
  mouSigned: boolean
  approvedForNewProjects: boolean
  recommendationSummary: string | null
  countries: CatalogueRef[]

  /**
   * DERIVED, AND READ-ONLY. The distinct union of the languages of this
   * partner's LINKED, ACTIVE contacts, recomputed server-side on every read —
   * not a field anybody sets. No write payload carries it and the partner form
   * offers no control for it; the set moves when a contact is created, edited,
   * deactivated or adopted.
   *
   * AN EMPTY ARRAY IS A FACT, not a blank. A contact is no longer required to
   * declare a language, so empty no longer means only "no active contact" —
   * it now means "no active contact WITH a language on file", which covers
   * three cases indistinguishably: none added, all deactivated, or the active
   * ones just haven't recorded one. Rendering it as an absent field would lose
   * that it is a fact at all, whichever of those it is.
   */
  languages: CatalogueRef[]

  servedProgramAreas: CatalogueRef[]
  programAreaJudgements: ProgramAreaJudgement[]
  redFlags: CatalogueRef[]
  /**
   * Named, retired tags included — a retired tag the partner already carries is
   * still read back, and stays on the partner until an edit drops it. Written
   * by the profile endpoint (`tagIds`), never by compliance.
   */
  tags: CatalogueRef[]
  bankAccounts: BankAccount[]
  /**
   * The designated primary contact, embedded in full, or null when none is
   * designated. Set through its own endpoint (`PUT /{id}/primary-contact`) —
   * never through the profile update.
   */
  primaryContact: PrimaryContact | null

  /**
   * The partner's overall assessment figure — the STORED PROJECTION of what
   * `GET /api/partners/{id}/assessment-score` computes live as `overallScore`.
   *
   * READ-ONLY, and on no write payload. It is recomputed server-side inside the
   * transaction of every rating recorded or retracted, so it arrives current on
   * every full-partner response — including the bodies returned by the status,
   * approval, MoU, compliance and primary-contact writes, which this layer
   * adopts wholesale.
   *
   * `null` means no live ratings. NOT `0` — zero is outside the 1–5 range a
   * rating can carry, so it could only ever be a rendering mistake.
   *
   * THE TWO FIGURES ARE COMPUTED DIFFERENTLY ON PURPOSE and must always agree.
   * That makes two GETs the cheapest available check on the projection, and it
   * is also why the assessment tab renders the endpoint's figure rather than
   * this one: a disagreement should surface as a diagnostic, not as a screen
   * contradicting itself in place.
   */
  assessmentScore: number | null

  createdOnUtc: string

  // ── Record audit, NAMED ────────────────────────────────────────────────────
  // The partner audit-fields change resolves the audit columns on the partner
  // read model to `{ id, name }`, like the domain fields below. `null` when the
  // id resolves to no user, or (for `lastModified*`) when never edited.
  createdBy: UserRef | null
  lastModifiedOnUtc: string | null
  lastModifiedBy: UserRef | null

  /**
   * When and by whom the due-diligence status last changed. `null` on partners
   * whose status has not changed since the stamp was introduced — no backfill.
   */
  dueDiligenceChangedOnUtc: string | null
  dueDiligenceChangedBy: UserRef | null

  // ── Approval / MoU audit trail, set by their own endpoints ────────────────
  // WHO acted arrives NAMED, as `{ id, name }` — the shape every other user
  // reference in this app carries (`Note.author`, `Task.assignee`,
  // `Project.manager`, `PartnerAssessmentRating.ratedBy`). These two were
  // typed as bare strings for a while and the detail header interpolated one
  // into a tooltip, which rendered `[object Object]` against a real response.
  approvedOnUtc: string | null
  approvedBy: UserRef | null
  approvalReason: string | null
  mouSignedOnUtc: string | null
  mouSignedBy: UserRef | null
}

/**
 * One recorded act on a partner, from `GET /api/partners/{id}/activity`.
 *
 * `action` is the backend's identifier (`ApprovalRevoked`, `Suspended`, …); the
 * UI derives its label from it rather than mapping it, so an action the backend
 * adds later still renders.
 *
 * TWO FIELDS NAME THE SAME PERSON and only one of them can be read. `actor` is
 * the domain field and is what the trail renders; `createdBy` is the audit
 * column and is a bare id.
 *
 * This comment used to say `createdBy` was "modelled so attribution appears the
 * moment it starts being populated". The prediction was right and the field was
 * wrong: attribution arrived as `actor`, `createdBy` began carrying an id, and
 * every panel spent that window printing a GUID under each entry.
 */
export interface PartnerActivityEntry {
  id: string
  action: string
  description: string
  occurredOnUtc: string

  /**
   * WHO PERFORMED THE ACT, named. `null` on entries recorded before the backend
   * began resolving it — nobody knows who did those, and the API says so by
   * sending null rather than by guessing.
   */
  actor: UserRef | null
  /**
   * The audit column: the same user's BARE identifier, stamped by an
   * interceptor. Modelled because it is on the wire, and never rendered —
   * `actor` above answers the same question with a name, and this one answers
   * it with a GUID on the single screen whose job is naming people.
   */
  createdBy: string | null
}

/** Paged envelope — `page`, matching `PartnersPage`, though the request sends `pageNumber`. */
export interface PartnerActivityPage {
  items: PartnerActivityEntry[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

// ─────────────────────────────── Write models ──────────────────────────────

export interface CreatePartnerBankAccount {
  accountNo: string
  accountName: string
  bankName: string
  branch: string | null
  address: string | null
  swiftCode: string | null
  iban: string | null
  currency: string
  isOfficial: boolean
}

/** A `{ programAreaId, role }` judgement on write (role = programAreaRole code). */
export interface CreatePartnerJudgement {
  programAreaId: string
  role: string
}


/**
 * Payload for `PUT /api/partners/{id}` — the profile: what the partner IS.
 *
 * NOT `CreatePartnerPayload`. That type carries the compliance fields this
 * endpoint does not accept, plus a `status` that would try to demote a live
 * partner back to Draft. Reusing it here is the sharpest mistake available in
 * this area, so the two are separate types rather than one with omissions.
 *
 * FULL REPLACE. Every setter behind this endpoint clears its slice before
 * writing — `SetCountries` empties the list, `ReplaceBankAccounts` empties the
 * accounts. An omitted field is DELETED, not preserved. Callers must send the
 * complete object every time, including fields the user never touched.
 *
 * One exception worth knowing: `servedProgramAreaIds` clears only the rows the
 * partner claims to serve. The judgement rows written by the compliance endpoint
 * live in the same collection under different roles and survive untouched.
 */
export interface UpdatePartnerProfilePayload {
  name: string
  partnerTypeId: string | null
  email: string | null
  phone: string | null
  website: string | null
  addressLine1: string | null
  addressLine2: string | null
  /**
   * The city catalogue row, by id. Together with `addressCountryId` it forms a
   * PAIR the server checks: a city that is not of the address country is a 400
   * naming `AddressCityId`. Both are required.
   */
  addressCityId: string | null
  addressState: string | null
  addressPostalCode: string | null
  addressCountryId: string | null
  countryIds: string[]
  servedProgramAreaIds: string[]
  /**
   * FULL REPLACE like the rest: omitted or empty clears every tag. At most 50.
   * A retired tag may be kept but not newly added — once dropped it cannot
   * come back, so the picker keeps the held ones selectable.
   */
  tagIds: string[]
  bankAccounts: CreatePartnerBankAccount[]
}

/*
 * NO `languageIds` HERE, on this payload or on the create one that extends it.
 * The endpoint stopped accepting it when a partner's languages became derived
 * from its contacts — and an unknown JSON property is IGNORED rather than
 * rejected, so sending it still answers 200 and drops the value. In this form
 * the loss is not even quiet: the group is reassigned from the response, so the
 * user watches their edit revert in place.
 */

/**
 * Payload for `PUT /api/partners/{id}/compliance` — the compliance slice: what
 * we THINK of the partner. Disjoint from the profile write; no field appears in
 * both, because a judgement made internally is not a fact the partner declared.
 *
 * FULL REPLACE, same as the profile — omitting `redFlagIds` clears the flags.
 *
 * `dueDiligenceStatus` is the one genuinely required field: it records a process
 * someone worked to complete, and a silent default would undo that work.
 *
 * NO `riskLevel`, AND THAT IS NOT AN OMISSION. The level is derived server-side
 * from the partner's assessment score — `Unassessed` until somebody rates it —
 * and no endpoint accepts one. Recording a rating is what moves it.
 *
 * `programAreaJudgements` clears only the judged rows; the partner's own claim
 * about what it serves is written by the profile endpoint and survives.
 */
export interface UpdateCompliancePayload {
  /** Required. Enum code: `NotStarted | InProgress | Approved | Rejected`. */
  dueDiligenceStatus: string | null
  recommendationSummary: string | null
  redFlagIds: string[]
  programAreaJudgements: CreatePartnerJudgement[]
}

/**
 * Payload for `POST /api/partners` — the only write that takes everything at
 * once, which is exactly what this composition says: create is the profile plus
 * the compliance slice plus an initial status.
 *
 * `dueDiligenceStatus` IS OMITTED, and that is a correction rather than a narrowing. It was declared because
 * this type extended the whole compliance payload, but the create request has no such member — unknown JSON
 * properties are ignored, so the form was sending a value that was silently discarded, and the partner was born
 * `NotStarted` while the user watched their choice vanish. `Omit` keeps the coupling that matters (a field
 * added to the shared slices still forces a decision here) without asserting a field the endpoint does not take.
 *
 * Editing splits the same fields back across the two writes above. `status` sits in neither, because changing
 * it after creation is an ACT with its own endpoint and its own audit entry, not a field to overwrite.
 */
export interface CreatePartnerPayload
  extends UpdatePartnerProfilePayload,
  Omit<UpdateCompliancePayload, 'dueDiligenceStatus'> {
  status: 'Draft' | 'Active'
}
