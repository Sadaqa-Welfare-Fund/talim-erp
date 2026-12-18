/**
 * Client-side format checks for the free-text contact fields every form in the
 * app collects. Pure and framework-free, so partner, contact and project forms
 * agree instead of each carrying its own regex that drifts from the others.
 *
 * These exist to give the user an answer BEFORE a round trip. The backend is the
 * real validator and re-checks everything; a check here that disagrees with it
 * is worse than no check, in both directions:
 *
 *   - looser than the server → the form says OK and the API answers 400
 *   - stricter than the server → the form rejects a value the API would store,
 *     and a record created by seed or import becomes uneditable through the UI
 *
 * So the phone rule below is a translation of the server's, not an invention.
 */

/** Mirrors `PhoneNumber.MaxLength` in the shared kernel. */
const PHONE_MAX_LENGTH = 64

/**
 * Translated from `PhoneNumber.PhoneRegex`:
 * `^[+]*[(]{0,1}[0-9]{1,4}[)]{0,1}[-\s\./0-9]*$`
 *
 * Note what it means, because it is narrower than it looks: parentheses are
 * allowed only around the LEADING group, so `(555) 010-9999` is accepted while
 * `+1 (555) 010-9999` is not. That is the server's rule today. The previous
 * client regex accepted the second form, and the user learnt it was rejected
 * only from the 400.
 */
const PHONE_SHAPE = /^\+*\(?\d{1,4}\)?[\d\s./-]*$/

/**
 * The shape alone accepts a single digit followed by punctuation — `0-----`
 * satisfies both this regex and the server's. A count of the digits themselves
 * is what makes the check mean anything, and it is the one rule here that is
 * deliberately stricter than the backend: a partner or contact phone with fewer
 * than seven digits is a typo, not a short code.
 */
const PHONE_MIN_DIGITS = 7

/**
 * Deliberately not RFC 5322. The only thing a form can usefully rule out is a
 * value with no `@`, no domain, or whitespace in it — anything past that is
 * decided by whether mail is deliverable, which no regex knows.
 */
const EMAIL_SHAPE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

/** Scheme is required: a bare `example.org` resolves relative to the app. */
const URL_SHAPE = /^https?:\/\/[^\s.]+\.[^\s]+$/

export function isValidEmail(value: string): boolean {
  return EMAIL_SHAPE.test(value.trim())
}

export function isValidPhone(value: string): boolean {
  const trimmed = value.trim()
  if (trimmed.length > PHONE_MAX_LENGTH) return false
  if (!PHONE_SHAPE.test(trimmed)) return false
  return (trimmed.match(/\d/g)?.length ?? 0) >= PHONE_MIN_DIGITS
}

export function isValidUrl(value: string): boolean {
  return URL_SHAPE.test(value.trim())
}
