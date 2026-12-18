/**
 * Global formatter utilities auto-imported by Nuxt.
 *
 * Prefer `useAppFormatters()` from `layers/shared/composables` for new code —
 * it covers the same surface plus additional helpers (timeAgo, formatDateRange,
 * toIsoDate, daysUntil, initials, formatRate).
 *
 * These thin wrappers stay here for auto-import in template expressions that
 * can't destructure a composable. Talim ERP uses en-AU / AUD.
 */

export function formatCurrency(value: number, currency = 'AUD'): string {
  return new Intl.NumberFormat('en-AU', { style: 'currency', currency }).format(value)
}

/**
 * DD/MM/YYYY (en-AU) — matches Sadaqa's project-wide date convention.
 * Accepts ISO string, Date, null/undefined.
 */
export function formatDate(date?: string | Date | null): string {
  if (!date) return '—'
  const d = date instanceof Date ? date : new Date(date)
  if (Number.isNaN(d.getTime())) return '—'
  return d.toLocaleDateString('en-AU', { day: '2-digit', month: '2-digit', year: 'numeric' })
}

/**
 * DD/MM/YYYY HH:mm — adds time to the DD/MM/YYYY date format.
 */
export function formatDateTime(date?: string | Date | null): string {
  if (!date) return '—'
  const d = date instanceof Date ? date : new Date(date)
  if (Number.isNaN(d.getTime())) return '—'
  const day = d.toLocaleDateString('en-AU', { day: '2-digit', month: '2-digit', year: 'numeric' })
  const time = d.toLocaleTimeString('en-AU', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })
  return `${day} ${time}`
}
