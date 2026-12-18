// Copied from sadaqa_erp/frontends/erp-web/layers/shared/utils/ledgerFigure.ts @ be50a83a (2026-09-29); sadaqa evolves it independently.
/**
 * Shared zero-detection for ledger figures.
 *
 * On a ledger surface a zero is set back to the rule colour rather than
 * printed at full ink — a count of nothing at full weight is a loud way of
 * saying nothing, and on a freshly provisioned organisation it produces a
 * whole page of confident zeroes that reads as a broken dashboard.
 *
 * This lives here rather than in either component because both need it and
 * they disagreed when they each had their own: LedgerMetric split ratios on
 * the slash and LedgerTally did not, so "0 / 0" was set back in the metric
 * band and printed at full ink one row below it.
 */

/** How a ratio value is joined for display, e.g. "48 / 14". */
const RATIO_SEPARATOR = ' / '

/** Splits a display value into its component figures. */
export function figureParts(value: number | string): string[] {
  return String(value).split(RATIO_SEPARATOR)
}

/**
 * A figure is zero when it has digits and every one of them is 0, whatever
 * unit or currency surrounds it: "0", "0 B", "0%", "₺0,00".
 * talim divergence: the origin compared the trimmed part to '0', so a
 * formatted zero ("0 B" from formatBytes) printed at full ink.
 */
const ZERO_PART = /^[^\d]*0+(?:[.,]0+)?[^\d]*$/

/**
 * True when every figure in the value is zero. A ratio counts as zero only
 * when BOTH sides are — "48 / 0" is a real reading and must stay at full ink.
 */
export function isZeroFigure(value: number | string): boolean {
  return figureParts(value).every(part => ZERO_PART.test(part.trim()))
}
