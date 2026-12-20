/**
 * The admin view of a catalogue row.
 *
 * DIFFERENT FROM `CatalogueItem`, which the directory returns and every
 * `<select>` binds: that one is `{ id, name, code? }`, active rows only. This
 * one carries `isActive` and the audit stamps, and includes RETIRED rows — the
 * two things that make an admin route worth having.
 *
 * One interface with optional fields rather than three, because the three shapes
 * differ only in which of `description` and `code` are present, and every
 * consumer here already knows its catalogue's shape from the registry.
 */
export interface CatalogueRow {
  /** A GUID as a string. Sent back exactly as received. */
  id: string
  name: string
  /** Only on `name+description` catalogues. `null` when cleared. */
  description?: string | null
  /** Only on `name+code` catalogues. Exactly three letters. */
  code?: string | null

  /**
   * FALSE MEANS RETIRED, not deleted. The row stops being offered on new records
   * and stays on every record already referencing it. There is no delete in this
   * contract at all.
   */
  isActive: boolean

  createdOnUtc: string
  createdBy: string | null
  lastModifiedOnUtc: string | null
  lastModifiedBy: string | null
}

/**
 * The `POST` body for one row. The endpoint takes an ARRAY of these — one row is
 * an array of one.
 *
 * It is idempotent: a name or code that already exists is skipped silently and
 * case-insensitively, as are duplicates within the payload. The response is
 * `201` with NO BODY, which is why `create` returns a `CreateOutcome` built by
 * comparison rather than a count of what was sent.
 */
export interface CreateCatalogueRow {
  name: string
  /** `name+description` only. Empty becomes `null` server-side. */
  description?: string | null
  /** `name+code` only. */
  code?: string
}

/**
 * What an add actually did, as opposed to what was asked for.
 *
 * Established by comparing the rows before the write with the rows after the
 * reload, because `201` with no body says nothing about which rows the server
 * skipped. Both lists hold NAMES — they are what a caller recognises, even for
 * currencies, where the code is what the comparison keyed on.
 */
export interface CreateOutcome {
  created: string[]
  /** Already present before the write, so the server left them alone. */
  skipped: string[]
}

/**
 * The `PUT` body.
 *
 * FULL REPLACEMENT of every editable field — omitting `description` CLEARS it —
 * which is why `isActive` is required rather than optional: retiring a row is
 * this same call with `isActive: false` and everything else unchanged.
 *
 * A partial-update shape would let a rename silently clear a description, and
 * would make retiring look like a different operation than it is.
 */
export interface UpdateCatalogueRow {
  name: string
  isActive: boolean
  description?: string | null
  code?: string
}
