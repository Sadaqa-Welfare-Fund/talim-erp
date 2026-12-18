/**
 * Partner API routes. `useApi()` prefixes `/api/proxy`, so `list` resolves to
 * `${gateway}/api/partners`.
 */
export const PARTNER_ROUTES = {
  list: '/api/partners',
  /**
   * Portfolio counts for the stats strip and breakdown. Takes NO query
   * parameters — it always describes every partner, whatever their status. The
   * list's eleven filters are silently IGNORED here (unknown keys are not
   * validated), which is exactly why none should be sent: parameters on the wire
   * would tell a reader the figures are filtered. Same permission as the list,
   * `srm:partners.read`.
   */
  statistics: '/api/partners/statistics',
  get: (id: string) => `/api/partners/${id}`,
  create: '/api/partners',
  /**
   * Profile write — what the partner IS. FULL REPLACE: an omitted field is
   * cleared, not left alone. Does not accept compliance, status, approval or MoU.
   */
  update: (id: string) => `/api/partners/${id}`,
  /** Replace the partner's tag set and nothing else. `PUT { tagIds }` → the full partner. */
  tags: (id: string) => `/api/partners/${id}/tags`,
  /**
   * Compliance write — what we THINK of the partner: due diligence, risk, red
   * flags, programme-area judgements. Also a full replace, and disjoint from
   * `update`: no field appears in both.
   *
   * NOT the assessment. That word now means the partner's RATINGS and score,
   * which live under `/api/partners/{id}/assessment-*` and are never written
   * here — see `partner-assessment-routes.ts`.
   */
  compliance: (id: string) => `/api/partners/${id}/compliance`,
  /** Single router for the whole lifecycle — activate/suspend/archive/restore. */
  changeStatus: (id: string) => `/api/partners/${id}/status`,
  /** Gate for new projects. `PUT`, despite what `docs/api.md` used to say. */
  setApproval: (id: string) => `/api/partners/${id}/approval`,
  /**
   * Records the memorandum as signed. `POST`, no body → full partner.
   *
   * POST AND NOT PUT, unlike every other write on this list. The endpoint takes
   * nothing and names no field: it registers an ACT, and the three columns it
   * stamps — signed, when, by whom — are its record rather than its arguments.
   * A `PUT` here answers 405.
   *
   * ONE WAY. There is no unsign: the client hides the control once `mouSigned`
   * is true, and no endpoint clears it. That is why this act confirms and the
   * approval — which flips back on a second click — does not.
   */
  signMou: (id: string) => `/api/partners/${id}/mou`,
  /** Paged audit trail, newest first. Takes `pageNumber` / `pageSize`. */
  activity: (id: string) => `/api/partners/${id}/activity`,
  /** Designate the partner's primary contact. `PUT { contactId }` → full partner. */
  setPrimaryContact: (id: string) => `/api/partners/${id}/primary-contact`,
} as const
