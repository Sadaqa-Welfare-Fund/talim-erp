import { CONTACT_ROUTES } from '../constants/contact-routes'
import type { ContactPage } from '../types/contact'

/**
 * The contacts validator's ceiling (`InclusiveBetween(1, 100)`). Asking for the
 * largest page keeps the common case at one request.
 */
const MAX_PAGE_SIZE = 100

/**
 * Reads a partner's roster as bare identifiers, for callers that need the WHOLE
 * set rather than a page of it.
 *
 * A PLAIN CALL COMPOSABLE, not a store — the shape `useIdentityAdmin` uses, and
 * for the same reason: this holds no state anybody renders, so a store would
 * give it a lifetime and a singleton nobody wants.
 *
 * <strong>Deliberately NOT `useContactsStore.loadFor`</strong>, and each of the
 * three reasons is on its own sufficient:
 *
 *   IT PAGES AT FIVE. A caller building a filter from its result would silently
 *   drop everything past the fifth contact — no error, no empty state, just a
 *   result that looks complete. That is the failure `useNotesListStore` already
 *   records having shipped once, as a "too many notes" bug report.
 *
 *   IT FILTERS TO ACTIVE. The `notes` capability states that notes are never
 *   gated on the owner's state, because "a note is a record of fact and is often
 *   most valuable precisely then". Hiding a departed contact's notes would apply
 *   that gate one level up.
 *
 *   IT IS A SINGLETON, shared with `PartnerContactsPanel`. Calling it from
 *   another tab resets that panel's roster and page number.
 */
export function useContactRoster() {
  const api = useApi()

  /**
   * Every contact identifier belonging to a partner, active or not.
   *
   * PAGES UNTIL EXHAUSTED rather than asking for one large page and stopping.
   * The difference only shows above a hundred contacts, which is exactly when
   * stopping would be wrong and invisible — the caller would get a shorter
   * filter and a shorter feed, both of which look like the data.
   *
   * `isActive` is OMITTED rather than sent as `true` or `false`: the endpoint's
   * own default is no restriction, and sending the parameter at all would put a
   * decision on the wire that this read does not make.
   *
   * There is a second ceiling this loop does not protect against, worth knowing
   * before it is met: a caller spreading these into a query string spends about
   * 48 bytes per id, against Kestrel's 8 KB request line — so near 160 contacts
   * the REQUEST becomes the limit, not the paging. That is the point at which
   * resolving the relationship server-side stops being optional.
   */
  async function listContactIdsForPartner(partnerId: string): Promise<string[]> {
    const ids: string[] = []
    let pageNumber = 1
    let hasMore = true

    while (hasMore) {
      const page = await api.get<ContactPage>(CONTACT_ROUTES.list, {
        partnerId,
        pageNumber,
        pageSize: MAX_PAGE_SIZE,
      })

      ids.push(...page.items.map((contact) => contact.id))
      // The server's own page count is the stop condition. Deriving one locally
      // would mean guessing at the total, and guessing short is the silent
      // failure this loop exists to prevent.
      hasMore = pageNumber < page.totalPages
      pageNumber += 1
    }

    return ids
  }

  return { listContactIdsForPartner }
}
