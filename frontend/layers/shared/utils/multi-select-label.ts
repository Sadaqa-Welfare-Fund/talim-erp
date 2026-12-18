/**
 * Closed-trigger text of a multiple `USelectMenu`, written the way PrimeVue's
 * MultiSelect wrote it, so the filter bars read the same after the move:
 * the chosen labels joined by `, ` while there are at most `maxLabels` of
 * them, then a count (`countLabel`, `{0}` being the number chosen; PrimeVue's
 * default wording is "{0} items selected"). An empty choice gives `''`, which
 * the caller renders as the placeholder.
 *
 * A chosen id missing from `items` (retired from its catalogue, or the
 * catalogue not loaded yet) shows as the bare id, as the Nuxt UI control
 * itself does for an unmatched value.
 */
export interface MultiSelectLabelOptions {
  maxLabels?: number
  countLabel?: string
  valueKey?: string
  labelKey?: string
}

export const DEFAULT_COUNT_LABEL = '{0} items selected'

export function selectedLabels(
  values: readonly unknown[] | null | undefined,
  items: readonly object[],
  { valueKey = 'id', labelKey = 'name' }: Pick<MultiSelectLabelOptions, 'valueKey' | 'labelKey'> = {},
): string[] {
  return (values ?? []).map((v) => {
    const item = items.find((i) => (i as Record<string, unknown>)[valueKey] === v) as Record<string, unknown> | undefined
    return item ? String(item[labelKey]) : String(v)
  })
}

/** True when the choice is past `maxLabels` and shows as a count. */
export function isCollapsedToCount(values: readonly unknown[] | null | undefined, maxLabels?: number): boolean {
  return maxLabels != null && (values?.length ?? 0) > maxLabels
}

export function multiSelectLabel(
  values: readonly unknown[] | null | undefined,
  items: readonly object[],
  { maxLabels, countLabel = DEFAULT_COUNT_LABEL, valueKey, labelKey }: MultiSelectLabelOptions = {},
): string {
  if (!values?.length) return ''
  if (isCollapsedToCount(values, maxLabels)) return countLabel.replace('{0}', String(values.length))
  return selectedLabels(values, items, { valueKey, labelKey }).join(', ')
}
