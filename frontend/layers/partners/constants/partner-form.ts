/**
 * The partner form's write model: the shape the controls bind to, which group
 * (and therefore which endpoint) owns each field, and the mapping in both
 * directions between that shape and the API.
 *
 * Extracted from `PartnerForm.vue` so the part that decides WHAT GETS SENT is
 * testable on its own. The rule that each save must not persist another group's
 * unsaved edits is the whole point of the split, and it is not something to
 * verify by clicking.
 */
import type {
  CreatePartnerBankAccount,
  PartnerDetail,
  UpdateCompliancePayload,
  UpdatePartnerProfilePayload,
} from '../types/partner'

export type FormGroup = 'basic' | 'compliance' | 'banking'

/** Empty string → null so optional fields are omitted rather than sent blank. */
function orNull(v: string): string | null {
  return v.trim() ? v.trim() : null
}

export interface FormState {
  name: string
  partnerType: string | null // partnerTypeId
  dueDiligenceStatus: string | null // enum code
  email: string
  phone: string
  website: string
  addressLine1: string
  addressLine2: string
  /** The chosen city's ID, not its name. See `UpdatePartnerProfilePayload`. */
  addressCityId: string | null
  addressState: string
  addressPostalCode: string
  addressCountry: string | null // addressCountryId
  countries: string[] // countryIds
  programAreas: string[] // servedProgramAreaIds (role = Serves)
  tags: string[] // tagIds
  recommendedFor: string[] // programAreaIds judged RecommendedFor
  cautionFor: string[] // programAreaIds judged CautionFor
  avoidFor: string[] // programAreaIds judged AvoidFor
  redFlags: string[] // redFlagIds
  recommendationSummary: string
}

/**
 * Which group owns each field — and, through that, which endpoint writes it.
 *
 * This is not a layout preference. It is the API's own partition: `basic` and
 * `banking` are the two halves of `PUT /api/partners/{id}`, `compliance` is
 * `PUT /api/partners/{id}/compliance`, and no field is written by both. Bank
 * accounts live outside `FormState` in their own ref, so `banking` is empty here
 * and is compared separately.
 */
export const GROUP_FIELDS = {
  basic: [
    'name',
    'partnerType',
    'email',
    'phone',
    'website',
    'addressLine1',
    'addressLine2',
    'addressCityId',
    'addressState',
    'addressPostalCode',
    'addressCountry',
    'countries',
    'programAreas',
    'tags',
  ],
  compliance: [
    'dueDiligenceStatus',
    'recommendationSummary',
    'redFlags',
    'recommendedFor',
    'cautionFor',
    'avoidFor',
  ],
  banking: [],
} as const satisfies Record<FormGroup, readonly (keyof FormState)[]>

/**
 * Maps a partner read model onto form values. Read refs are `{ id, name }`
 * objects; the form and the write payloads both work in ids and enum codes.
 *
 * Extracted rather than inlined into the seed because saving re-derives the same
 * mapping from the response — and two copies of it would drift.
 */
export function formStateFrom(d: PartnerDetail): FormState {
  const judged = (role: string) =>
    d.programAreaJudgements.filter((j) => j.role === role).map((j) => j.id)
  return {
    name: d.name,
    partnerType: d.partnerType?.id ?? null,
    dueDiligenceStatus: d.dueDiligenceStatus?.id ?? null,
    email: d.email ?? '',
    phone: d.phone ?? '',
    website: d.website ?? '',
    addressLine1: d.address?.line1 ?? '',
    addressLine2: d.address?.line2 ?? '',
    addressCityId: d.address?.city?.id ?? null,
    addressState: d.address?.state ?? '',
    addressPostalCode: d.address?.postalCode ?? '',
    addressCountry: d.address?.country?.id ?? null,
    countries: d.countries.map((c) => c.id),
    // `d.languages` is deliberately NOT mapped in. It is derived from the
    // partner's active contacts, no write accepts it, and a form field for it
    // would belong to no group — which the guard at the bottom of this file
    // refuses to compile.
    programAreas: d.servedProgramAreas.map((p) => p.id),
    tags: d.tags.map((t) => t.id),
    recommendedFor: judged('RecommendedFor'),
    cautionFor: judged('CautionFor'),
    avoidFor: judged('AvoidFor'),
    redFlags: d.redFlags.map((r) => r.id),
    recommendationSummary: d.recommendationSummary ?? '',
  }
}

/**
 * The profile slice, built from whichever values the caller nominates.
 *
 * The parameters exist because of FULL REPLACE. Basic and Banking share this one
 * endpoint, so each save must transmit the other's fields too — and taking them
 * from the live form would make each button persist edits nobody asked it to:
 *
 *   user edits "name", leaves it unsaved, saves a bank account
 *     → the name goes to the server as a side effect
 *
 * Passing the last-saved values for the group NOT being saved keeps each button
 * honest while still sending a complete object.
 */
export function buildProfilePayload(
  basics: FormState,
  accounts: CreatePartnerBankAccount[],
): UpdatePartnerProfilePayload {
  return {
    name: basics.name.trim(),
    partnerTypeId: basics.partnerType,
    email: orNull(basics.email),
    phone: orNull(basics.phone),
    website: orNull(basics.website),
    addressLine1: orNull(basics.addressLine1),
    addressLine2: orNull(basics.addressLine2),
    addressCityId: basics.addressCityId,
    addressState: orNull(basics.addressState),
    addressPostalCode: orNull(basics.addressPostalCode),
    addressCountryId: basics.addressCountry,
    countryIds: [...basics.countries],
    servedProgramAreaIds: [...basics.programAreas],
    tagIds: [...basics.tags],
    bankAccounts: accounts.map((a) => ({ ...a })),
  }
}

/**
 * The compliance slice. Always from the live form: Compliance owns its own
 * endpoint, so nothing else can be dragged along by saving it.
 *
 * The three judgement lists collapse back into one array here — they are split
 * in the form only so each role gets its own picker.
 */
export function buildCompliancePayload(form: FormState): UpdateCompliancePayload {
  return {
    dueDiligenceStatus: form.dueDiligenceStatus,
    recommendationSummary: orNull(form.recommendationSummary),
    redFlagIds: [...form.redFlags],
    programAreaJudgements: [
      ...form.recommendedFor.map((programAreaId) => ({ programAreaId, role: 'RecommendedFor' })),
      ...form.cautionFor.map((programAreaId) => ({ programAreaId, role: 'CautionFor' })),
      ...form.avoidFor.map((programAreaId) => ({ programAreaId, role: 'AvoidFor' })),
    ],
  }
}

/** The six address fields the form holds. A structural subset of `FormState`, so `form` can be passed. */
export interface AddressParts {
  addressLine1: string
  addressLine2: string
  addressCityId: string | null
  addressState: string
  addressPostalCode: string
  addressCountry: string | null
}

/**
 * The address rule, and the reason it is a pure function here rather than a branch inside the component: it
 * decides WHAT GETS SENT, which is this module's job, and it is the one rule whose direction is easy to get
 * backwards.
 *
 * The address is optional. When any of the six parts is supplied there IS an address, and it needs its anchor:
 * line 1 and the country. The city is optional — a country with no city is a legitimate partial address, the
 * same way the contacts module treats its own location. A city with no country is not.
 *
 * Returns errors keyed by the `FormState` field they belong to, so the caller merges them into its own map.
 */
export function addressErrors(v: AddressParts): Record<string, string> {
  const supplied
    = !!v.addressLine1.trim()
    || !!v.addressLine2.trim()
    || !!v.addressState.trim()
    || !!v.addressPostalCode.trim()
    || !!v.addressCityId
    || !!v.addressCountry

  if (!supplied) return {}

  const errors: Record<string, string> = {}
  if (!v.addressLine1.trim())
    errors.addressLine1 = 'Address line 1 is required when an address is supplied'
  if (!v.addressCountry) errors.addressCountry = 'Country is required when an address is supplied'
  return errors
}

/**
 * Fails the BUILD if a field is added to `FormState` without being assigned to a
 * group. The alternative is a map that silently drifts: the new field would
 * never mark its group dirty, so its Save button would stay disabled while the
 * user watched themselves type — and nothing would point at the cause.
 */
type UngroupedField = Exclude<keyof FormState, (typeof GROUP_FIELDS)[FormGroup][number]>
const _everyFieldIsGrouped: UngroupedField extends never ? true : never = true
void _everyFieldIsGrouped
