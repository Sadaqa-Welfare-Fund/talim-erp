/**
 * Inflight-promise dedup. Overlapping callers in the same tick share one
 * promise; rejections reset the slot so the next caller can retry.
 */
export function createDedupedFetcher<T = void>(fetcher: () => Promise<T>): () => Promise<T> {
  let inflight: Promise<T> | null = null
  return function run(): Promise<T> {
    if (inflight) return inflight
    inflight = (async () => {
      try {
        return await fetcher()
      } finally {
        inflight = null
      }
    })()
    return inflight
  }
}
