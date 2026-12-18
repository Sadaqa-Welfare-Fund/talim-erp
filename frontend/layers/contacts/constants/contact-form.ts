/**
 * The contact form's write model: the shape the controls bind to, and the
 * mapping in both directions between that shape and the API.
 *
 * Extracted from `ContactForm.vue` so the part that decides WHAT GETS SENT
 * (and what counts as valid) is testable without mounting the component —
 * the same split `partner-form.ts` uses for `PartnerForm.vue`.
 */
import type { ContactDetail, CreateContactPayload } from '~~/layers/contacts/types/contact'

export interface FormState {
  name: string
  jobTitle: string
  contactType: string | null
  email: string
  phone: string
  whatsapp: string
  emergencyContact: string
  preferredChannel: string | null
  additionalEmails: string[]
  additionalPhones: string[]
  cityId: string | null
  country: string | null
  languages: string[]
  tags: string[] // tagIds
  partnerId: string | undefined
}

/** The create-mode seed — every field blank/unset. */
export function blankForm(): FormState {
  return {
    name: '',
    jobTitle: '',
    contactType: null,
    email: '',
    phone: '',
    whatsapp: '',
    emergencyContact: '',
    preferredChannel: null,
    additionalEmails: [],
    additionalPhones: [],
    cityId: null,
    country: null,
    languages: [],
    tags: [],
    partnerId: undefined,
  }
}

/**
 * Maps a contact read model onto form values, for the edit prefill. Every
 * nullable read field falls back to the form's own empty representation
 * (`''` for text, `null`/`undefined` for references) rather than leaking
 * `null` into a control that expects a string.
 */
export function formStateFrom(c: ContactDetail): FormState {
  return {
    name: c.name,
    jobTitle: c.jobTitle ?? '',
    contactType: c.contactType?.id ?? null,
    email: c.email ?? '',
    phone: c.phone ?? '',
    whatsapp: c.whatsapp ?? '',
    emergencyContact: c.emergencyContact ?? '',
    preferredChannel: c.preferredChannel?.id ?? null,
    additionalEmails: [...c.additionalEmails],
    additionalPhones: [...c.additionalPhones],
    cityId: c.city?.id ?? null,
    country: c.country?.id ?? null,
    languages: c.languages.map((l) => l.id),
    tags: c.tags.map((t) => t.id),
    partnerId: c.partner?.id ?? undefined,
  }
}

const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
const PHONE_RE = /^\+?[0-9][0-9\s()-]{5,}$/

export type Errors = Record<string, string>

/**
 * Pure validation — the same rules `ContactForm.vue` enforces before submit.
 *
 * `contactType`, `preferredChannel`, `cityId` and `country` are NOT required
 * here: the backend accepts all four as null (contact-optional-fields plan),
 * and the frontend stopped inventing a stricter rule on top. The `≥1
 * language` check is gone for the same reason — it was only ever a frontend
 * rule, and forcing a language pick to save an unrelated edit (e.g. adding a
 * job title to a quickly-created contact) served no one.
 *
 * The one rule that survives is the server's own, restated so the form
 * catches it before the round trip: a city cannot be sent without a country.
 * A country on its own is fine.
 */
export function validateContactForm(form: FormState): Errors {
  const e: Errors = {}
  const req = (v: string) => !!v.trim()

  if (!req(form.name)) e.name = 'Name is required'

  if (!req(form.email)) e.email = 'Email is required'
  else if (!EMAIL_RE.test(form.email.trim())) e.email = 'Enter a valid email address'

  if (!req(form.phone)) e.phone = 'Phone is required'
  else if (!PHONE_RE.test(form.phone.trim())) e.phone = 'Enter a valid phone number'

  // Optional, but format-checked once it holds anything.
  if (req(form.whatsapp) && !PHONE_RE.test(form.whatsapp.trim()))
    e.whatsapp = 'Enter a valid phone number'

  // Each additional value is format-checked; the message names the offender.
  const badEmail = form.additionalEmails.find((v) => !EMAIL_RE.test(v.trim()))
  if (badEmail) e.additionalEmails = `Invalid email: ${badEmail}`
  const badPhone = form.additionalPhones.find((v) => !PHONE_RE.test(v.trim()))
  if (badPhone) e.additionalPhones = `Invalid phone: ${badPhone}`

  // The server's rule, restated: a city needs its country. The reverse is fine.
  if (form.cityId && !form.country) e.cityId = 'Select a country before a city'

  return e
}

/**
 * preferredChannel is typed `string | null` on both payloads, so the same
 * return shape satisfies the create payload (optional key) and the update
 * payload (required key, nullable value) without a cast.
 */
export function buildContactPayload(
  form: FormState,
): CreateContactPayload & { preferredChannel: string | null, tagIds: string[] } {
  const trim = (v: string) => v.trim()
  return {
    name: trim(form.name),
    cityId: form.cityId,
    countryId: form.country,
    contactType: form.contactType,
    email: trim(form.email),
    phone: trim(form.phone),
    jobTitle: trim(form.jobTitle) || null,
    whatsapp: trim(form.whatsapp) || null,
    emergencyContact: trim(form.emergencyContact) || null,
    preferredChannel: form.preferredChannel,
    languageIds: form.languages,
    // Always sent, even empty: the edit is a full replace, and an omitted tagIds clears every tag.
    tagIds: [...form.tags],
    additionalEmails: form.additionalEmails.map(trim),
    additionalPhones: form.additionalPhones.map(trim),
    // Omit the optional partner when none is selected.
    ...(form.partnerId ? { partnerId: form.partnerId } : {}),
  }
}
