import type { CatalogueItem } from '~~/layers/shared/types/catalogue'
import type { ModuleStatistics, StatusBucket } from '~~/layers/shared/types/statistics'
import type { UserRef } from '~~/layers/identity/types/access'

/**
 * The owning partner, as embedded in a contact read model: id + display name,
 * no `code` (so it is NOT a `CatalogueItem`). Null when the contact is not
 * linked to a partner — a contact may be created unlinked and adopted later.
 */
export interface PartnerRef {
  id: string
  name: string
}

/**
 * A contact person, as returned by `GET /api/contacts`.
 *
 * Contacts are their own resource, not a field of the partner read model — the
 * embedded `partner` is the link, and the endpoint also filters on a
 * `partnerId` query param rather than nesting contacts inside the partner.
 *
 * READ/WRITE ASYMMETRY: the read model embeds `partner: { id, name }`, while the
 * create/update payloads take a flat `partnerId` — the same shape the contract
 * already uses for `country` (read) vs `countryId` (write).
 *
 * `contactType` is NOT the partner's primary contact, despite carrying a
 * `Primary` value. It is a category — `Primary`, `Finance`, `Technical`,
 * `Emergency` — that several of a partner's contacts may share. The partner's
 * designation of ONE contact lives on the partner: `Partner.primaryContact`,
 * which the partner detail now embeds in full and surfaces in its own card.
 * The two can disagree, so neither substitutes for the other. The contacts
 * roster still renders no type column — the designation is answered by that
 * card, so a `Primary` chip in the roster would only re-open the confusion.
 *
 * `country`, `preferredChannel`, and `contactType` reuse `CatalogueItem`. Their
 * `id` is a GUID for entity catalogues (country) and the enum code for status
 * catalogues (`Email`, `Primary`) — the same asymmetry `CatalogueItem` already
 * absorbs everywhere else.
 */
export interface Contact {
  id: string
  name: string
  /** Null on contacts recorded without a role. */
  jobTitle: string | null
  /**
   * A CATALOGUE REFERENCE, not a display string. Cities became a catalogue
   * parented under country; the `id` here is exactly what `cityId` accepts back
   * on a write.
   *
   * Typed `string` for a while, which failed quietly: `[object Object]` in four
   * location lines, and an edit form seeded with an object that then
   * round-tripped to the server.
   */
  city: CatalogueItem | null
  country: CatalogueItem | null
  email: string | null
  phone: string | null
  preferredChannel: CatalogueItem | null
  contactType: CatalogueItem | null
  isActive: boolean
  /** The owning partner, or null when the contact is unlinked. */
  partner: PartnerRef | null
  createdOnUtc: string
}

/**
 * `GET /api/contacts/statistics` — the counts behind the stats strip. No
 * parameters; see `ModuleStatistics` for the shared rules and for what the
 * `by`/`with` prefixes mean.
 *
 * NO STATUS AXIS, AND THAT IS NOT AN OMISSION. A contact has no lifecycle —
 * activity is a boolean, published as the `active` scalar. `total` counts every
 * contact including the inactive ones, so `active <= total` always, and the two
 * figures side by side are not a contradiction.
 *
 * NO `byPartner`, DELIBERATELY. A partner is an aggregate, not a catalogue: a
 * per-partner axis would grow with the business, have no payload ceiling, and
 * need a lookup per bucket. Membership is published as the `linkedToPartner`
 * scalar instead.
 *
 * TWO PAIRS THAT SHARE A WORD AND NOT A MEANING:
 *
 *   byContactType[Primary]  vs  primaryForPartner
 *     The first is a CATEGORY several of a partner's contacts may share; the
 *     second is the partner's designation of ONE contact. The doc block on
 *     `Contact` above already draws this line, and the roster carries no type
 *     column so it cannot be re-blurred.
 *
 *   byPreferredChannel[WhatsApp]  vs  whatsappReachable
 *     Prefers WhatsApp versus HAS a WhatsApp number. Different questions, and
 *     in practice very different numbers.
 *
 * `primaryForPartner` counts CONTACTS, not partners. The two agree only because
 * the write path clears the incumbent when a new primary is designated — an
 * application invariant, not a database one (the index is not unique). If that
 * path ever breaks, this figure moving is the bug becoming visible.
 */
export interface ContactStatistics extends ModuleStatistics {
  /** Contacts whose active flag is set. Complement is `total - active`. */
  active: number
  /** Contacts owned by a partner. Complement is the standalone ones. */
  linkedToPartner: number
  /** CONTACTS designated primary by some partner — see the note above. */
  primaryForPartner: number
  /** Contacts holding a WhatsApp number — reachability, not preference. */
  whatsappReachable: number
  /** Contacts with an emergency contact recorded. */
  emergencyContactOnFile: number

  // ── Partitions: each contact in exactly one bucket, sum === total ──────────
  /**
   * CLOSED — Primary, Finance, Technical, Operations, Emergency, Other, then
   * an `"Unspecified"` bucket for contacts with no contact type recorded.
   * That bucket is NOT an enum member and nothing can ever be set to it; it
   * is always present, even at zero, appended last after the real members.
   */
  byContactType: StatusBucket[]
  /**
   * CLOSED — Phone, Email, WhatsApp, then an `"Unspecified"` bucket for
   * contacts with no preferred channel recorded. Same rules as
   * `byContactType`'s trailing bucket: not a member, never settable, always
   * present, always last.
   */
  byPreferredChannel: StatusBucket[]
  /**
   * OPEN — country catalogue: GUID ids, count-desc order, unused countries
   * omitted. A PARTITION, because a contact has exactly one country — while
   * partners' `withOperatingCountry` is a TALLY over many. Same concept, opposite
   * arithmetic: nothing keyed on "country" may be shared between the two.
   *
   * Unlike the closed axes above, this one's `"Unspecified"` bucket is NOT
   * always there: it appears only when at least one contact has no country
   * recorded, and it is OMITTED entirely at zero, per the open-axis rule
   * that only values in use are published. When it does appear it sorts
   * FIRST, ahead of count-descending order, so a client capping the axis
   * from the head does not silently discard it. Find it by `id`, never by
   * assuming index 0 — whether it's there, and where, depends on the data.
   */
  byCountry: StatusBucket[]

  // ── Tally: 0..N per contact, sum relates to NOTHING ───────────────────────
  /** OPEN — contacts per spoken language. Never divide a bucket by `total`. */
  withLanguage: StatusBucket[]
}

/**
 * The paged envelope. Requests take `pageNumber` while the response names it
 * `page` — the same asymmetry `PartnersPage` and `PartnerActivityPage` carry.
 */
export interface ContactPage {
  items: Contact[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/**
 * The contacts query. `partnerId` scopes to one partner's roster; omitting it
 * lists across all partners (what the standalone `/contacts` page will do).
 * `isActive` left undefined means "no restriction" — see `useContactsStore`.
 */
export interface ContactsListParams {
  partnerId?: string
  isActive?: boolean
  pageNumber: number
  pageSize: number
}

/**
 * A single contact's full profile, as returned by `GET /api/contacts/{id}`.
 *
 * A superset of the list `Contact`: it adds the fields the list omits —
 * `whatsapp`, `emergencyContact`, `languages`, the additional email/phone
 * collections — plus the created/modified audit columns. The owning `partner`
 * (id + name) is inherited from `Contact`; both endpoints embed the same shape.
 */
export interface ContactDetail extends Contact {
  whatsapp: string | null
  emergencyContact: string | null
  languages: CatalogueItem[]
  /** The tags this contact carries, by name. Retired tags it already held still appear. */
  tags: CatalogueItem[]
  additionalEmails: string[]
  additionalPhones: string[]
  createdBy: string | null
  lastModifiedOnUtc: string | null
  lastModifiedBy: string | null
}

/**
 * One entry in a contact's audit trail, from `GET /api/contacts/{id}/activity`.
 * Same shape as `PartnerActivityEntry`; the label is derived from `action`
 * rather than mapped, so an action the backend adds later still renders.
 *
 * Attribution comes from `actor`, never from `createdBy` — see
 * `PartnerActivityEntry`, where the distinction is written out.
 */
export interface ContactActivityEntry {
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

/** The paged audit envelope — `page` on the response, as elsewhere. */
export interface ContactActivityPage {
  items: ContactActivityEntry[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/**
 * The `POST /api/contacts` create body. Scalars carry catalogue CODES/GUIDs the
 * same way the read model does: `contactType` and `preferredChannel` are enum
 * codes (`Primary`, `Email`), `countryId`/`languageIds` are entity GUIDs.
 *
 * `preferredChannel` is restricted to `Email`/`Phone` at create (WhatsApp only
 * becomes selectable via update once a number exists) — that rule survives, but
 * an omitted channel is left null, not defaulted to `Email`. `partnerId` is
 * optional — a contact may be created unlinked and associated later.
 *
 * `additionalEmails`/`additionalPhones` are multi-value string arrays (entered
 * via `InputChips`). There is no create-time status (unlike the partner's `Draft`).
 */
export interface CreateContactPayload {
  name: string
  /**
   * The city catalogue row, by id, or null. With `countryId` it forms a PAIR the server checks: a city that is
   * not of that country is a 400 naming `CityId`, and a city with NO country is a 400 for the same field.
   * A country on its own is fine.
   */
  cityId: string | null
  countryId: string | null
  contactType: string | null
  email: string
  phone: string
  jobTitle?: string | null
  whatsapp?: string | null
  emergencyContact?: string | null
  preferredChannel?: string | null
  languageIds?: string[]
  /** The contact's tags. Each must exist; a retired tag is refused unless the contact already holds it. Max 50. */
  tagIds?: string[]
  additionalEmails?: string[]
  additionalPhones?: string[]
  partnerId?: string | null
}

/**
 * The `PUT /api/contacts/{id}` body — a FULL REPLACE. Every field the endpoint
 * owns MUST be present on every save: an omitted (or blank) field is CLEARED,
 * not left alone. `isActive` is deliberately absent — activeness is owned by the
 * separate `POST /active` endpoint. `preferredChannel` is a required KEY here
 * (must be present, unlike `CreateContactPayload` where it's optional) — but,
 * like `cityId`/`countryId`/`contactType` above, its VALUE may be `null`: the
 * server does not require a channel choice, and neither does the form anymore.
 * It accepts all three channels here (WhatsApp becomes selectable once a
 * number exists, per `CreateContactPayload`'s note).
 *
 * Same shape as `CreateContactPayload`, kept as its own type so the full-replace
 * contract is documented at the call site rather than inferred.
 */
export interface UpdateContactPayload {
  name: string
  /** See `CreateContactPayload.cityId`. */
  cityId: string | null
  countryId: string | null
  contactType: string | null
  email: string
  phone: string
  preferredChannel: string | null
  jobTitle?: string | null
  whatsapp?: string | null
  emergencyContact?: string | null
  languageIds?: string[]
  /** FULL REPLACE like the rest: omitting it clears every tag the contact holds, hence required. */
  tagIds: string[]
  additionalEmails?: string[]
  additionalPhones?: string[]
  partnerId?: string | null
}
