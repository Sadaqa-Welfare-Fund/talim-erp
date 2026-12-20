/**
 * Reference-data catalogue types, sourced from `GET /api/srm/catalogues`.
 *
 * Every catalogue entry is a `{ id, name }` pair. `id` is the value the backend
 * persists and accepts back on create/update — a GUID for entity catalogues
 * (country, partnerType, …) or the enum code for status catalogues (riskLevel,
 * partnerStatus, …). `name` is the display label. The service never interprets
 * `id`; it only passes it through, so consumers stay agnostic to which
 * catalogues are DB-backed vs enum-backed.
 */
export interface CatalogueItem {
  id: string
  name: string
  /**
   * Stable short code, present on catalogues that have one (e.g. `currency` →
   * `USD`, `country` → `YEM`); `null` otherwise. Used where the persisted value
   * is the code rather than the id (e.g. a bank account's currency).
   */
  code: string | null
  /**
   * The row this one hangs off, on PARENTED catalogues. `city` is the only one
   * today, parented under `country`.
   *
   * OPTIONAL RATHER THAN A SEPARATE TYPE, because the directory returns one
   * FLAT array for `?types=country,city` and expects the caller to group by
   * this field. A parented subtype would have to be narrowed back out of that
   * array on arrival, and the endpoint types it optional at the source.
   *
   * Absent on every unparented catalogue. A consumer that reads it on one of
   * those is asking a question the row cannot answer.
   */
  parentId?: string | null
}

/**
 * Every catalogue type the endpoint returns. Expressed as a union so callers get
 * autocomplete and an invalid type is a compile-time error. Adding a catalogue
 * later is a one-line edit here.
 */
export const CATALOGUE_KEYS = [
  'country',
  'language',
  'programArea',
  'partnerType',
  'campaignType',
  'redFlag',
  'projectType',
  'currency',
  'riskLevel',
  'partnerStatus',
  'programAreaRole',
  'dueDiligenceStatus',
  'contactType',
  'contactChannel',
  'campaignStatus',
  'projectStatus',
  'projectPriority',
  // Task catalogues. `taskType` and `tag` are DB-backed (id = the row's GUID);
  // `taskStatus` and `taskPriority` come from code (id = the SmartEnum name,
  // e.g. `InProgress`, `Urgent`) — the same split `projectStatus` already sits on.
  'taskType',
  'tag',
  'taskStatus',
  'taskPriority',
  // DB-backed (id = the row's GUID). Populated from the DIRECTORY route, which
  // every caller may read; the admin `/document-types` route needs
  // `srm:catalogues.read`, returns retired rows, and must not fill a form.
  'documentType',
  /**
   * THE ONLY PARENTED CATALOGUE. A city hangs off a country and carries
   * `parentId`; every other key here is flat.
   *
   * It was missing while `cityId` was already REQUIRED on partner and contact
   * writes and accepted on project writes — the union held 22 of the 23 the
   * endpoint serves, compiled perfectly, and made the field unsendable. A union
   * that is merely VALID rather than COMPLETE fails silently, which is the
   * argument for treating "covers every catalogue" as the requirement rather
   * than "rejects an invalid key".
   *
   * Rarely fetched through this directory: a form wants ONE country's cities
   * and asks the country-scoped route for them. See `CITY_ROUTES`.
   */
  'city',
] as const

/**
 * Every catalogue type the endpoint returns. Derived from the array above so the
 * set is ENUMERABLE AT RUNTIME, which is what lets a test assert that the
 * registry covers all of them.
 *
 * It was a bare union, and a bare union cannot be counted: `city` was missing
 * from it while `cityId` was already required on three modules' writes, and
 * nothing failed. A union that is merely VALID rather than COMPLETE compiles
 * perfectly and makes the field it omits unsendable.
 */
export type CatalogueKey = typeof CATALOGUE_KEYS[number]

/** The endpoint response shape: a partial map of catalogue key → items. */
export type CatalogueMap = Partial<Record<CatalogueKey, CatalogueItem[]>>
