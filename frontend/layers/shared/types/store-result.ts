/**
 * StoreResult — the shape a mutating store action returns so callers branch on
 * success/failure without catching thrown errors. HTTP errors are still
 * surfaced centrally by `useApi` (toast / redirect); a store may catch those and
 * map them into a `StoreResult` where the caller needs to react (navigate, show
 * an inline error).
 *
 *   const res = await store.create(payload)
 *   if (res.isSuccess) res.data.id   // narrowed to the entity
 *   else res.error                   // failure branch
 *
 * `errors` on the failure branch is OPTIONAL and carries the server's raw
 * field-indexed dictionary (ASP.NET `ProblemDetails.errors`, e.g. a batch
 * create's `Contacts[1].Email`) through to a caller that has several rows on
 * screen and needs to know WHICH one failed — `useContactStore.create` is the
 * first store to populate it. Most actions never set it; `error` alone (a
 * flattened message) remains what every other caller reads.
 */
export type StoreResult<T = void> =
  | { isSuccess: true; data: T }
  | { isSuccess: false; data?: undefined; error?: string; errors?: Record<string, string[]> }

/** `ok(data)` — success constructor. */
export function ok<T>(data: T): StoreResult<T> {
  return { isSuccess: true, data }
}

/** `fail(error?, errors?)` — failure constructor. `errors` is the optional field-indexed dictionary above. */
export function fail(error?: string, errors?: Record<string, string[]>): StoreResult<never> {
  return { isSuccess: false, error, errors }
}
