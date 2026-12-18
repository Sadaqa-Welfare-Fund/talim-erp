/**
 * Feeds the application's own colours into Chart.js.
 *
 * Chart.js paints from ITS OWN DEFAULTS and reads no CSS variable: left alone it
 * produces a surface that belongs to no design system and goes unreadable in one
 * of the two colour modes. So the palette is passed in explicitly, and — because
 * these are plain values rather than reactive styles — recomputed when the mode
 * changes, which is why everything here hangs off `useColorMode()`.
 *
 * The palettes are deliberately SHORT and FIXED. A categorical hue is assigned by
 * position in a stable list, never generated and never cycled: a colour that
 * changes when a row moves position encodes the ranking twice and the identity
 * not at all. Where an axis has more members than the list, the surplus folds
 * into one muted step rather than inventing hues.
 *
 * Every value comes from layers/shared/theme/tokens.ts — the Ledger's warm
 * surface ramps and the entity hues, as hex (tests/unit/tokens-derived.test.ts
 * keeps those in step with the stylesheets). Nothing here is a stock colour.
 */
import { computed } from 'vue'
import { card, chartCategorical, surface, surfaceDark } from '~~/layers/shared/theme/tokens'

export function useChartTheme() {
  const mode = useColorMode()
  const dark = computed(() => mode.value === 'dark')

  /** Ink for labels and legends. Text never wears a series colour. */
  const ink = computed(() => (dark.value ? surfaceDark[400] : surface[600]))
  const inkStrong = computed(() => (dark.value ? surfaceDark[100] : surface[900]))
  /** The sheet a mark sits on — used for the hairline gap between segments. */
  const sheet = computed(() => (dark.value ? card.dark : card.light))
  /** The Ledger hairline rule. */
  const grid = computed(() => (dark.value ? surfaceDark[700] : surface[200]))

  /**
   * Categorical hues, in fixed order: the entity dots' hues (tokens.ts
   * `chartCategorical`), so a ring on this page sits in the same world as the
   * chips elsewhere, without claiming to identify a module — these identify
   * members of one axis.
   */
  const categorical = computed<string[]>(() => [...(dark.value ? chartCategorical.dark : chartCategorical.light)])

  /** The surplus step: the firm rule colour. */
  const muted = computed(() => (dark.value ? surfaceDark[600] : surface[300]))

  /**
   * Shared options. The legend is OFF in every chart on this page: each card
   * prints its members and counts as text beside the mark, because a slice is a
   * comparison and never a figure. A tooltip still names the member, for the
   * reader who hovers a segment.
   */
  const baseOptions = computed(() => ({
    responsive: true,
    maintainAspectRatio: false,
    plugins: {
      legend: { display: false },
      tooltip: {
        backgroundColor: sheet.value,
        titleColor: inkStrong.value,
        bodyColor: ink.value,
        borderColor: grid.value,
        borderWidth: 1,
        padding: 10,
        displayColors: true,
      },
    },
  }))

  // `ink`, `inkStrong` and `grid` stay internal: they exist to dress the tooltip
  // inside `baseOptions`, and nothing outside this file has ever needed them.
  return { categorical, muted, surface: sheet, baseOptions }
}
