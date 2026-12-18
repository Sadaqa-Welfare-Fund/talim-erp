/**
 * `list` with `value` ticked in or out — a boolean UCheckbox standing in for
 * PrimeVue's array-mode Checkbox (`v-model="list" :value="value"`). Returns a
 * new array so a `ref<string[]>` sees the change.
 */
export function toggleIn<T>(list: readonly T[], value: T, on: boolean | 'indeterminate'): T[] {
  const without = list.filter((v) => v !== value)
  return on === true ? [...without, value] : without
}
