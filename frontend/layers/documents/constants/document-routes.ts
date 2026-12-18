/**
 * Document API routes. `useApi()` prefixes `/api/proxy`, so `list` resolves to
 * `/api/proxy/api/documents`.
 *
 * NO `GET /{id}`. The contract does not offer one and nothing needs it: the list
 * returns the complete record — every field, nothing deferred — so the details
 * dialog opens from the row it was already showing, with no request. A detail
 * ROUTE is absent for the same reason.
 *
 * `content` is the odd one out and is NOT called through `useApi`. It returns
 * bytes rather than JSON, and it is consumed as a plain URL in an `<img>` or a
 * link — see `contentUrl`.
 */
export const DOCUMENT_ROUTES = {
  /**
   * Paged documents, ordered `createdOnUtc` DESC with `id` DESC as the tiebreak,
   * so paging is stable. No sort parameter exists.
   */
  list: '/api/documents',
  /**
   * Library figures for the stats strip. Takes NO query parameters — it always
   * describes every document a read can reach. The list's filters are silently
   * IGNORED here (unknown keys are not validated), which is why none should be
   * sent. Same permission as the list, `srm:documents.read`.
   */
  statistics: '/api/documents/statistics',

  /** Replace a document's metadata — title, type, description. All three. */
  update: (id: string) => `/api/documents/${id}`,

  /**
   * Soft-delete. 204 on success.
   *
   * The contract says nothing about a repeat call, and this comment used to
   * claim one was harmless because it 404s. Even if it does, a 404 is NOT
   * harmless here: `useApi` toasts "Couldn't find that record" and rethrows, so
   * a double click would show the user an error for an act that succeeded.
   * Callers guard their own in-flight state rather than relying on the server
   * to be forgiving.
   */
  remove: (id: string) => `/api/documents/${id}`,
} as const

/**
 * The BROWSER-FACING url for a document's bytes, including the proxy prefix.
 *
 * Not part of `DOCUMENT_ROUTES` because it is not fed to `useApi` — it goes
 * straight into `<img src>` or an anchor, so it needs the `/api/proxy` prefix
 * that `useApi` would otherwise add itself.
 *
 * NO BEARER IS NEEDED HERE, and no fetch-to-blob dance either. That advice is
 * written for a client calling the gateway directly. This app goes through
 * `server/routes/api/proxy/[...path].ts`, which reads the OIDC session from the
 * request cookie and adds the Authorization header itself. So the browser sends
 * its cookie, the proxy adds the token, and the bytes come back — with no fetch,
 * no `createObjectURL` and no lifetime to revoke.
 *
 * The response carries `Content-Disposition: attachment`. An `<img>` ignores it
 * and renders; a navigation honours it and downloads. Both behaviours are wanted
 * — see the preview and download call sites.
 */
export function contentUrl(id: string): string {
  return `/api/proxy/api/documents/${id}/content`
}
