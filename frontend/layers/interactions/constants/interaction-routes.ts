/**
 * Interaction API routes. `useApi()` prefixes `/api/proxy`, so `feed` resolves
 * to `${gateway}/api/interactions`.
 *
 * TWO ROUTES, BOTH READS, and there is nothing else to add: the feed owns no
 * rows. It composes the activity the modules already record, so there is no
 * write, no `GET /{id}` — a feed item is the whole of what was recorded — and
 * no delete. An audit trail that could be edited would not be one.
 */
export const INTERACTION_ROUTES = {
  /**
   * The system-wide feed, paged and newest-first, with the id as the tiebreak so
   * entries written in one transaction cannot drift between pages.
   *
   * Filters, all optional and ANDed with each other: `entityTypes` (repeat the
   * parameter per value), an inclusive `from`/`to` window over the occurrence
   * time, `actorUserId`, and an exact `action`.
   *
   * `entityTypes` names MODULES, not records — "everything about this partner"
   * is not a question this endpoint answers, and it already has a screen: the
   * partner's own activity tab.
   *
   * Paging is bounded twice. `pageNumber` >= 1 and `pageSize` within 1..100 like
   * every list here, plus a DEPTH ceiling of 1000 rows: the feed is merged from
   * five logs, so serving page P at size S costs the top P×S rows from each, and
   * a request past the ceiling is a 400 rather than a slow 200.
   */
  feed: '/api/interactions',
  /**
   * The action codes the logs hold, each naming the entity types that record it.
   *
   * Takes NO parameters and describes the vocabulary, not the feed in view: an
   * action recorded once and never since is still a legal filter value, and that
   * is exactly when somebody goes looking for it.
   *
   * This exists so the action filter offers values that EXIST. A list of codes
   * held in this client would be wrong on the day it was written — the backend
   * emits 22 of them from ~40 handlers, and a hand-built list missed
   * `LinkedToPartner` and `UnlinkedFromPartner` on the first attempt.
   *
   * Same permission as the feed.
   */
  actions: '/api/interactions/actions',
} as const
