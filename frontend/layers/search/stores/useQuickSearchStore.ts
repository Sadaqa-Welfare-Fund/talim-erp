import { SEARCH_ROUTES } from '../constants/search-routes'
import type { QuickSearchResponse, SearchEntityType } from '../types/search'

/** Hits per type the palette asks for. */
export const QUICK_PER_TYPE = 5
/** Quiet time after the last keystroke before the palette asks. */
export const QUICK_DEBOUNCE_MS = 200
/** The backend's cap on `q`, in characters (the field's `maxlength` too). */
export const QUICK_MAX_LENGTH = 200
/** The backend's cap on words that carry a letter or digit. */
export const QUICK_MAX_TOKENS = 8

/**
 * The backend's own rules for the quick endpoint, mirrored so a refused query
 * is never sent (`useApi` would toast the 400 after every debounce):
 * - some token holds a run of at least two letters or digits (`a`, `a b c`,
 *   `--`, `a-b` are refused);
 * - at most 200 characters, trimmed;
 * - at most 8 words that hold a letter or digit (punctuation-only words do not count).
 */
export function isQuickSearchable(q: string): boolean {
  const t = q.trim()
  if (t.length > QUICK_MAX_LENGTH) return false
  if (!/[\p{L}\p{N}]{2}/u.test(t)) return false
  return t.split(/\s+/).filter(w => /[\p{L}\p{N}]/u.test(w)).length <= QUICK_MAX_TOKENS
}

/**
 * useQuickSearchStore — the ⌘K palette's query, its type limiter and the last
 * answer from `GET /api/srm/search/quick`.
 *
 * DEBOUNCED, AND STALE ANSWERS ARE DROPPED. Every ask takes a sequence number;
 * an answer whose number is no longer the latest is ignored, so a slow reply
 * to "wa" can never overwrite the reply to "water". Dropping the query below
 * the minimum bumps the number too, which voids anything still in flight.
 *
 * `types` is the reader's own choice and is sent only when non-empty. The
 * caller keeps it to readable types. The backend honours it, so a limited
 * reply holds only those types; the per-type `counts` and `allTotal` the chips
 * show therefore come from the last UNLIMITED reply for the same query. When
 * the query changes under a limiter, both are asked for in parallel; toggling
 * a type for an unchanged query asks only for the limited reply.
 *
 * `resultQ` is the (trimmed) query `result` answers, so a caller can tell the
 * hits on screen belong to an older query while a newer one is pending.
 */
export const useQuickSearchStore = defineStore('quickSearch', () => {
  const q = ref('')
  const types = ref<SearchEntityType[]>([])
  const result = ref<QuickSearchResponse | null>(null)
  const loading = ref(false)
  const failed = ref(false)
  const resultQ = ref<string | null>(null)
  const unlimited = ref<{ q: string, counts: Partial<Record<SearchEntityType, number>>, total: number } | null>(null)

  /** Per-type counts of the last unlimited reply, when it answers the same query as `result`. */
  const counts = computed(() => unlimited.value && unlimited.value.q === resultQ.value ? unlimited.value.counts : undefined)
  const allTotal = computed(() => unlimited.value && unlimited.value.q === resultQ.value ? unlimited.value.total : undefined)

  const searchable = computed(() => isQuickSearchable(q.value))

  let timer: ReturnType<typeof setTimeout> | null = null
  let seq = 0

  function cancel(): void {
    if (timer) clearTimeout(timer)
    timer = null
    seq++
    loading.value = false
  }

  async function fetchNow(): Promise<void> {
    timer = null
    const mine = ++seq
    const asked = q.value.trim()
    const base = { q: asked, perType: QUICK_PER_TYPE }
    const limited = types.value.length > 0
    const api = useApi()
    const ask = (params: Record<string, unknown>) =>
      api.get<QuickSearchResponse>(SEARCH_ROUTES.quick, params, { forbidden: 'soft', toast: false })
    loading.value = true

    // Under a limiter, the chip counts need an unlimited reply for this query too.
    if (limited && unlimited.value?.q !== asked) {
      ask(base).then((res) => {
        if (q.value.trim() === asked) remember(asked, res)
      }, () => { /* counts stay unknown; the limited reply still answers */ })
    }
    try {
      const res = await ask(limited ? { ...base, types: types.value.join(',') } : base)
      if (mine !== seq) return
      result.value = res
      resultQ.value = asked
      failed.value = false
      if (!limited) remember(asked, res)
    }
    catch {
      if (mine !== seq) return
      result.value = null
      resultQ.value = null
      failed.value = true
    }
    finally {
      if (mine === seq) loading.value = false
    }
  }

  function remember(asked: string, res: QuickSearchResponse): void {
    const byType: Partial<Record<SearchEntityType, number>> = {}
    for (const g of res.groups) byType[g.entityType] = g.count
    unlimited.value = { q: asked, counts: byType, total: res.total }
  }

  function schedule(): void {
    cancel()
    if (!searchable.value) {
      result.value = null
      resultQ.value = null
      failed.value = false
      return
    }
    loading.value = true
    timer = setTimeout(() => void fetchNow(), QUICK_DEBOUNCE_MS)
  }

  function setQuery(value: string): void {
    q.value = value
    schedule()
  }

  function setTypes(value: readonly SearchEntityType[]): void {
    types.value = [...value]
    schedule()
  }

  function reset(): void {
    cancel()
    q.value = ''
    types.value = []
    result.value = null
    resultQ.value = null
    unlimited.value = null
    failed.value = false
  }

  return { q, types, result, resultQ, counts, allTotal, loading, failed, searchable, setQuery, setTypes, reset }
})
