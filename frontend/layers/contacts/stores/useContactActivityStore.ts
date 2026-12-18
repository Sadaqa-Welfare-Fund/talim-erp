import { CONTACT_ROUTES } from '../constants/contact-routes'
import type { ContactActivityEntry, ContactActivityPage } from '../types/contact'

/**
 * Fixed, and deliberately not user-configurable — the same five the partner
 * audit panel uses, via `AppPaginator`. The panel needs a height ceiling no
 * matter how long the contact's history grows.
 */
const PAGE_SIZE = 5

/**
 * Owns a contact's audit trail — a paged collection, so it lives apart from
 * `useContactStore`, which owns the entity's own fields. A direct mirror of
 * `usePartnerActivityStore`: the query (including the contact id) is owned here
 * so the paginator can drive a page change without re-supplying it, pages
 * REPLACE rather than accumulate, and the paginator's zero-based page is
 * translated to the API's one-based page in one place.
 */
export const useContactActivityStore = defineStore('contactActivity', () => {
  const items = ref<ContactActivityEntry[]>([])
  const loading = ref(false)
  const contactId = ref<string | null>(null)
  const pageNumber = ref(1)
  const totalCount = ref(0)
  const totalPages = ref(0)

  async function load() {
    if (!contactId.value) return
    loading.value = true
    try {
      const api = useApi()
      const res = await api.get<ContactActivityPage>(CONTACT_ROUTES.activity(contactId.value), {
        pageNumber: pageNumber.value,
        pageSize: PAGE_SIZE,
      })
      items.value = res.items
      pageNumber.value = res.page
      totalCount.value = res.totalCount
      totalPages.value = res.totalPages
    }
    catch {
      // useApi already surfaced the error; keep whatever we already hold so a
      // failed page change doesn't wipe the entries the user is reading.
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Loads the newest page for a contact, replacing anything held. The panel
   * remounts on every tab open (the strip is lazy), so this both refreshes the
   * trail and prevents a previous visit's entries from lingering.
   */
  function loadFor(id: string) {
    contactId.value = id
    pageNumber.value = 1
    items.value = []
    return load()
  }

  /** Moves to another page of the trail. */
  function setPage({ page }: { page: number }) {
    // The paginator is zero-based; the API is one-based. Page size is fixed, so
    // the event's `rows` is not read — there is no way to change it.
    pageNumber.value = page + 1
    return load()
  }

  return { items, loading, pageNumber, totalCount, totalPages, pageSize: PAGE_SIZE, loadFor, setPage }
})
