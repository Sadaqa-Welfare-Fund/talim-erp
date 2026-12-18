/**
 * The HTTP status a failed `useApi()` call carried, when it carried one.
 * ofetch's FetchError and Nuxt's createError both expose `statusCode` (ofetch
 * also `status`); a network failure has neither.
 */
export function httpStatusOf(e: unknown): number | undefined {
  if (!e || typeof e !== 'object') return undefined
  const { statusCode, status } = e as { statusCode?: unknown, status?: unknown }
  if (typeof statusCode === 'number') return statusCode
  if (typeof status === 'number') return status
  return undefined
}

/**
 * The record is not there for this user: 404, or 403 (the detail pages say
 * "may not exist or you may not have access"). Anything else is a failed read.
 */
export function isNotFound(e: unknown): boolean {
  const s = httpStatusOf(e)
  return s === 404 || s === 403
}
