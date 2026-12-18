/**
 * Shared Australian formatters (DD/MM/YYYY, en-AU, AUD). Every module uses
 * this rather than reimplementing date/number helpers per page.
 */

export function useAppFormatters() {
  function formatDate(iso?: string | Date | null): string {
    if (!iso) return '—'
    const d = iso instanceof Date ? iso : new Date(iso)
    if (Number.isNaN(d.getTime())) return '—'
    return d.toLocaleDateString('en-AU', { day: '2-digit', month: '2-digit', year: 'numeric' })
  }

  function formatDateLong(iso?: string | Date | null): string {
    if (!iso) return '—'
    const d = iso instanceof Date ? iso : new Date(iso)
    if (Number.isNaN(d.getTime())) return '—'
    return d.toLocaleDateString('en-AU', {
      weekday: 'long',
      day: 'numeric',
      month: 'long',
      year: 'numeric',
    })
  }

  function formatDateTime(iso?: string | Date | null): string {
    if (!iso) return '—'
    const d = iso instanceof Date ? iso : new Date(iso)
    if (Number.isNaN(d.getTime())) return '—'
    // "DD/MM/YYYY HH:mm", 24-hour, one space: en-AU alone would add a comma
    // and a 12-hour clock, and callers split on the space to take the time.
    const time = d.toLocaleTimeString('en-AU', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })
    return `${formatDate(d)} ${time}`
  }

  function formatDateRange(start?: string | Date | null, end?: string | Date | null): string {
    const a = formatDate(start)
    const b = formatDate(end)
    return a === b ? a : `${a} → ${b}`
  }

  function timeAgo(iso?: string | Date | null): string {
    if (!iso) return ''
    const d = iso instanceof Date ? iso : new Date(iso)
    const seconds = Math.floor((Date.now() - d.getTime()) / 1000)
    if (seconds < 60) return 'just now'
    const minutes = Math.floor(seconds / 60)
    if (minutes < 60) return `${minutes}m ago`
    const hours = Math.floor(minutes / 60)
    if (hours < 24) return `${hours}h ago`
    const days = Math.floor(hours / 24)
    if (days < 30) return `${days}d ago`
    const months = Math.floor(days / 30)
    if (months < 12) return `${months}mo ago`
    return `${Math.floor(months / 12)}y ago`
  }

  function humanize(text: string): string {
    return text.replace(/([A-Z])/g, ' $1').trim()
  }

  function initials(name?: string): string {
    if (!name) return '?'
    return name
      .split(' ')
      .filter(Boolean)
      .map((p) => p[0])
      .join('')
      .slice(0, 2)
      .toUpperCase()
  }

  // Guard with `== null` (not `!amount`) so a legitimate 0 still formats — and
  // accept nullable input to degrade to '—' like the date helpers.
  function formatCurrency(amount?: number | null, currency: string = 'AUD'): string {
    if (amount == null) return '—'
    return amount.toLocaleString('en-AU', { style: 'currency', currency })
  }

  function formatRate(rate: number | null, rateType: string, currency: string = 'AUD'): string {
    if (rate == null) return '—'
    const formatted = rate.toLocaleString('en-AU', { style: 'currency', currency })
    return `${formatted} / ${rateType}`
  }

  function daysUntil(iso?: string | Date | null): number | null {
    if (!iso) return null
    const d = iso instanceof Date ? iso : new Date(iso)
    return Math.ceil((d.getTime() - Date.now()) / 86400000)
  }

  function toIsoDate(d: Date): string {
    const year = d.getFullYear()
    const month = String(d.getMonth() + 1).padStart(2, '0')
    const day = String(d.getDate()).padStart(2, '0')
    return `${year}-${month}-${day}`
  }

  /**
   * A byte count as a human size — `340 KB`, `1.2 MB`.
   *
   * BINARY units (1024), which is what a file system and an upload limit both
   * mean. The API's ceiling is "10 MB" = 10 × 1024 × 1024, so decimal units
   * would render a file at that exact limit as 10.5 MB and read as over it.
   *
   * No decimal on bytes — "512 B" not "512.0 B" — and one everywhere above,
   * which is the precision a size column can use. Whole numbers still lose
   * their `.0`: 2 MB, not 2.0 MB.
   */
  function formatBytes(bytes?: number | null): string {
    if (bytes == null || !Number.isFinite(bytes) || bytes < 0) return '—'
    if (bytes < 1024) return `${bytes} B`
    const units = ['KB', 'MB', 'GB', 'TB']
    let value = bytes / 1024
    let unit = 0
    while (value >= 1024 && unit < units.length - 1) {
      value /= 1024
      unit++
    }
    // `Number()` drops a trailing `.0`, so 2 MB stays 2 MB.
    return `${Number(value.toFixed(1))} ${units[unit]}`
  }

  return {
    formatDate,
    formatDateLong,
    formatDateTime,
    formatDateRange,
    timeAgo,
    humanize,
    initials,
    formatCurrency,
    formatRate,
    daysUntil,
    toIsoDate,
    formatBytes,
  }
}
