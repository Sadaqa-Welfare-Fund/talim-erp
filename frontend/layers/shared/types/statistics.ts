/**
 * The BASE every module's statistics endpoint shares
 * (`GET /api/<module>/statistics`), used to feed a list page's stats strip.
 *
 * The endpoint takes NO PARAMETERS. It always describes the module's whole
 * population, never the current filter selection — a request that carries the
 * list's filters gets the same body back, because unknown query keys are
 * ignored rather than validated. The tiles it feeds answer "what does this
 * module hold", and the table below them answers something else.
 *
 * ONLY `total` IS SHARED, deliberately. This file first declared the whole
 * response as `{ total, byStatus }`, on the assumption that one shape fits every
 * module; partners disproved it immediately — campaigns publish a single status
 * axis, partners publish three enum partitions, a catalogue partition, two
 * tallies and three scalar counters. Each module therefore declares its own
 * response extending this base, and the alternative (a shared type widened with
 * optionals nobody can rely on) was rejected.
 *
 * ── The field-name prefix is a CONTRACT ────────────────────────────────────
 *   by<Axis>    partition — each record in exactly one bucket, sum === total
 *   with<Axis>  tally     — each record in 0..N buckets, sum relates to nothing
 *
 * Never divide a tally bucket by `total`: the numerator counts record-link
 * pairs and the denominator counts records, so the result is a plausible number
 * that answers no question. Percentages and share bars belong to partitions.
 *
 * ── Closed vs open axes ────────────────────────────────────────────────────
 *   closed (enum)      zero members always present; enum order; id is the
 *                      member name — a static icon/tone registry is possible.
 *                      A module MAY additionally publish one synthetic,
 *                      NON-MEMBER bucket (e.g. id `"Unspecified"`) for records
 *                      with no value at all on that dimension, in a fixed
 *                      position it defines. A registry lookup miss on that
 *                      reserved id is NOT "domain gained a member" — it's the
 *                      synthetic bucket, and it renders with the neutral
 *                      fallback presentation instead.
 *   open (catalogue)   zero members omitted; count desc then name asc; id is a
 *                      GUID — no registry, unbounded length, may be empty
 */

/** One bucket of an axis. `id` is an enum member name or a catalogue GUID. */
export interface StatusBucket {
  id: string
  name: string
  count: number
}

export interface ModuleStatistics {
  /**
   * The module's population total. COUNTS archived/terminal rows and EXCLUDES
   * soft-deleted ones, so every partition sums to it — and so it will exceed a
   * list's `totalCount` whenever the list hides archived rows or a filter is
   * applied.
   */
  total: number
}
