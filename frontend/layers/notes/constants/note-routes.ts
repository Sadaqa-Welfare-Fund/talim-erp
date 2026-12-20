/**
 * Note API routes. `useApi()` prefixes `/api/proxy`, so `list` resolves to
 * `${gateway}/api/notes`.
 *
 * THREE ROUTES, and the two that are missing are the point. There is no
 * `GET /{id}` — the list returns whole notes, so a second way to read one would
 * be a second shape to keep in step. And there is no `PUT` — the aggregate is
 * APPEND-ONLY, so correcting a note means retracting it and writing another.
 *
 * NEITHER WRITE NAMES ITS ACTOR. `POST` takes the author from the token and
 * `DELETE` compares against the same source, which is what makes the
 * author-only rule sound rather than conventional: the recorded author is
 * always whoever actually wrote it. `authorUserIds` on the list is a FILTER,
 * and the only place in this API that spells an author id at all.
 */
export const NOTE_ROUTES = {
  /**
   * Paged notes, ordered `createdOnUtc` DESC with `id` DESC as the tiebreak.
   *
   * Filters, all optional and all OR within themselves: `authorUserIds`,
   * `partnerIds`, `campaignIds`, `projectIds`, `contactIds`, `taskIds`, plus
   * `search` over the body and an inclusive `createdFrom`/`createdTo` window.
   * Different filters AND with each other.
   *
   * EVERY array filter is OR — there is no AND case here, unlike the task
   * list's `tagIds`. Each is a scalar column (a note has one author and at most
   * one owner), so ANDing two values would be unsatisfiable and return an empty
   * page for every multi-value request.
   *
   * A filter id that matches nothing is an empty page, not an error. Pagination
   * bounds are the only 400: `pageNumber` >= 1, `pageSize` within 1..100.
   */
  list: '/api/notes',
  /**
   * Counts for the stats strip. Takes NO query parameters — it always describes
   * every note a read can reach. The list's filters are silently IGNORED here
   * (unknown keys are not validated), which is why none should be sent. Same
   * permission as the list, `srm:notes.read`.
   */
  statistics: '/api/notes/statistics',
  /**
   * Write a note. `POST` → 201 with the created note.
   *
   * The `Location` header points at the COLLECTION, not the resource — there is
   * no `GET /{id}` to point at.
   */
  create: '/api/notes',
  /**
   * Retract a note. `DELETE` → 204, no body.
   *
   * Author-only: another author's note answers 403, not 404, because the caller
   * can already read that note in the list — hiding it would buy no secrecy and
   * cost the explanation. A note already retracted answers 404: retracted notes
   * do not exist for any read.
   *
   * The delete is soft server-side (the row survives, stamped), but nothing of
   * that is exposed. From here it is a delete.
   */
  retract: (id: string) => `/api/notes/${id}`,
} as const
