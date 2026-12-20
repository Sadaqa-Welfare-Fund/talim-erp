/**
 * A catalogue name in its canonical spacing: trimmed, every run of whitespace inside it (double space, tab, the
 * NBSP a paste brings in — JS `\s` covers them) collapsed to one space.
 *
 * STRICTER THAN THE BACKEND, on purpose. The domain only trims on save and the unique index is `lower("Name")`, so
 * "Foo  Bar" and "Foo Bar" are two rows to the server. The inline-create field posts the canonical name and compares
 * BOTH sides through `nameKey`, so typing "Foo  Bar" next to an existing "Foo Bar" selects the existing row instead
 * of creating a near-duplicate. Unicode normalisation (NFC, zero-width) is deliberately left to the backend: doing it
 * only here would widen the gap between the field and System Settings.
 */
export const canonical = (name: string): string => name.trim().replace(/\s+/g, ' ')

/** The comparison key: canonical spacing, case-insensitive — what the server's `lower("Name")` index compares. */
export const nameKey = (name: string): string => canonical(name).toLowerCase()
