/**
 * Hrefs for the ways of reaching someone, built from the value as it is written.
 *
 * `tel:` keeps only digits and a leading `+`: RFC 3966 does not allow the spaces
 * a number is usually written with, and some diallers stop at the first one.
 * WhatsApp wants the bare international digits, no `+`. A website without a
 * scheme gets `https://`, because a scheme-less href resolves against this app
 * instead of leaving it.
 */
export function telHref(phone: string): string {
  return `tel:${phone.replace(/[^\d+]/g, '')}`
}

export function whatsappHref(phone: string): string {
  return `https://wa.me/${phone.replace(/\D/g, '')}`
}

export function websiteHref(url: string): string {
  const u = url.trim()
  return /^https?:\/\//i.test(u) ? u : `https://${u}`
}
