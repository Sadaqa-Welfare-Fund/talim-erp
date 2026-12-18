/**
 * Design tokens consumed from TS code.
 *
 * Prefer Tailwind utility classes (`bg-surface-100`, `text-primary-600`) in
 * templates. These constants are only for places where you need a raw hex
 * string — e.g. passing `color` to a third-party library, PDF generation,
 * or inline `:style` expressions.
 *
 * DERIVED VALUES — keep matching ledger.css. The source of truth for every
 * colour is app/assets/css/ledger.css (the warm surface ramp at `:root` and
 * `:root.dark`, the default green primary ramp, the --ledger-* roles) and
 * ledger-ui.css (Nuxt UI's semantic tokens). These literals exist only for
 * code that cannot read a CSS variable (charts, PDFs, inline :style). Talim
 * runs as a single talim module in the green ramp and never sets
 * `data-brand`, so these literals match every screen.
 */

/** The warm LIGHT surface ramp — ledger.css `:root`. */
export const surface = {
  0: '#ffffff',
  50: '#f2eee5',
  100: '#ebe6db',
  200: '#ded8cc',
  300: '#b9b0a0',
  400: '#988f7d',
  500: '#6d6456',
  600: '#524b3f',
  700: '#3a352c',
  800: '#26221d',
  900: '#14120f',
  950: '#0b0a09',
} as const

/** The warm DARK surface ramp — ledger.css `:root.dark`, which re-authors the
 *  ramp for the indices dark mode uses (800 the SHEET, 900 the DESK, 700 the
 *  rule, 400 muted ink, 100 ink). tests/unit/tokens-derived.test.ts pins both
 *  ramps to the stylesheet. */
export const surfaceDark = {
  0: '#ffffff',
  50: '#f7f4ee',
  100: '#f2eee6',
  200: '#ded8cc',
  300: '#d7d4cd', // talim lift, see main.css
  400: '#c8c3bc', // talim lift, see main.css
  500: '#979188', // talim lift, see main.css
  600: '#4a453d',
  700: '#322e29',
  800: '#1b1917',
  900: '#0f0e0d',
  950: '#080807',
} as const

/** Sidebar surface — matches the live `AppSidebar` (`dark:bg-surface-800`). */
export const sidebar = {
  light: surface[0],
  dark: '#1b1917',
} as const

/** Body — the Ledger desk (`--ledger-desk`: surface-50 light, surface-900
 *  dark), matching the body{} rule in app/assets/css/main.css. */
export const body = {
  light: surface[50],
  dark: '#0f0e0d',
} as const

/** Card background — the Ledger sheet laid on the desk (`--ledger-sheet`:
 *  surface-0 light, surface-800 dark).
 *
 *  A card must NOT use `surface-900` in dark: that is the BODY colour above, so
 *  such a card is the exact shade of the page behind it and only its border
 *  separates the two. Reach for `dark:bg-surface-800`, as `AppCard` and
 *  `AppStatCard` do. */
export const card = {
  light: surface[0],
  dark: '#1b1917',
} as const

/** Semantic severity colours for charts and SVG that need raw hex — the
 *  `--ui-success|warning|error|info` Nuxt UI paints, light scheme. `success`
 *  is primary-600 (Ledger's success IS the primary); `warning` is
 *  --ledger-flash, `danger` --ledger-alert; `info` is ledger.css's sky, sadaqa's
 *  info hue (main.css pins it — Ledger itself has none). */
export const semantic = {
  success: '#114385', // primary-600
  warning: '#c98a00', // --ledger-flash
  danger: '#b3261e', // --ledger-alert
  info: '#2f6b8f', // sky-500
} as const

/** The same four in the dark scheme — Nuxt UI reads step 400 there. */
export const semanticDark = {
  success: '#5094f5', // primary-400
  warning: '#d9ab66', // amber-400 = dark --ledger-flash
  danger: '#cf6d5f', // red-400 = dark --ledger-alert
  info: '#6d94ad', // sky-400
} as const

/**
 * MODULE colours — which part of the app a thing belongs to, never what state it
 * is in.
 *
 * A SEPARATE AXIS FROM `Tone`, and kept apart deliberately. `Tone`
 * (success/warn/danger/info) is semantic: it judges. These are categorical and
 * judge nothing. Collapsing them would mean a "Contacts" card borrowing `danger`
 * to get red — reading as an alarm on a page where nothing is wrong, and leaving
 * `danger` meaning two incompatible things.
 *
 * TWO JOBS, one palette:
 *
 *   DISCRIMINATE — on a surface mixing modules, the hue says which one. The
 *   `/notes` feed lists notes from all five owner kinds; the chip colour alone
 *   says whether a note is about a partner or a task.
 *
 *   MARK BELONGING — on a surface that is entirely one module, every
 *   informational chip takes that module's colour. A task tag is violet on the
 *   tasks list, in the task detail, and inside the tasks panel embedded in a
 *   partner page — where it usefully says "this is task data" on a page that is
 *   not about tasks.
 *
 * WHICH CHIPS. Informational ones only — values that judge nothing: tags, types,
 * languages, plain facts. Status, priority and the exception flags keep their
 * semantic tone. The test is whether the value has a BAD option: "Cancelled"
 * does, "Turkish" does not.
 *
 * A consequence worth expecting: the SAME value can differ by page. "Turkish" is
 * cyan in a partner's languages and teal in a contact's, because the colour
 * reports the module, not the word.
 *
 * CLASS STRINGS, NOT HEX. This file previously carried `rating` / `risk` /
 * `status` blocks ported from the old Next.js app as `{ fg, bg }` hex pairs, expanded
 * into custom properties and `.rating-*` utility classes in main.css — with a
 * proper `.dark` override block, so the mechanism WORKED. It was still removed
 * with this block, because it had zero consumers: the app standardised on
 * `AppStatusChip` with Tailwind tones and never came back. Two mechanisms for one
 * job, one of them used by twenty-eight files and the other by none.
 *
 * The hex shape also costs a second file. Those constants had to be mirrored by
 * hand into main.css and kept in step — the header of this file says as much. A
 * class string is consumed where it is declared.
 *
 * Reach for hex here only when something genuinely cannot take a class: a chart,
 * a PDF, an inline `:style`.
 *
 * The hues avoid every semantic one. Red (error), amber (warn), the primary
 * green (success, actions) and sky (info) keep meaning only what they mean.
 * ledger.css collapses Tailwind's ramps onto five families, which would merge
 * campaign, task and notes into one plum and turn project into warn and
 * documents into the primary; main.css re-authors these ramps after it
 * ("talim divergence: the entity accents"). OKLCH hue of each 500 base:
 *
 *   project   orange    50°     documents lime     122°
 *   contact   teal     183°     partner   cyan     214°
 *   notes     indigo   282°     task      violet   302°
 *   campaign  fuchsia  332°
 *
 * against red 29°, amber 76°, green 151° and sky 238°.
 * tests/unit/ledger-entity-palette.test.ts keeps the seven distinct (15°+
 * apart), off the semantic hues, and at contrast.
 *
 * ONE KEY PER MODULE IN THE NAVIGATION, whether or not it has a chip to tint
 * yet. `notes` and `documents` were added on entering the sidebar rather than on
 * first use: the palette is a fixed set of hues that has to be divided up, and
 * choosing the last ones under pressure — with only the crowded gaps left — is
 * worse than choosing them while the whole circle is in view.
 *
 * NOT ALL SEVEN ARE NOTE OWNER KINDS. `NoteOwnerKind` is the five business
 * records a note attaches to; this table also colours the two Records modules,
 * which own notes and documents rather than being owned by them. `note-owner.ts`
 * maps the five explicitly and does not derive them from these keys.
 *
 * Near-neighbours, recorded rather than discovered later. CYAN (214°) sits 24°
 * before sky (238°) = info. INDIGO (282°) is 20° from violet (task), tolerable
 * only because a notes-module chip tints data inside the notes module, where a
 * task chip does not appear; put one beside the other and they read as one
 * family. ORANGE (50°)
 * sits between red (29°) and amber (76°). TEAL (183°) sits 32° past the primary
 * green (151°). LIME (122°) has the widest berth, 46° from amber and 29° from
 * green, which is why documents took it.
 *
 * Remaining free: rose-pink (~0°), wedged between red (29°) and fuchsia (332°).
 * An eighth module means either accepting that or reworking the set.
 *
 * Weights are 700/300 rather than the 600/400 `AppStatusChip` uses: these render
 * at 10–11px, where the darker step stays legible.
 */
export const entity = {
  partner: 'bg-cyan-50 text-cyan-700 dark:bg-cyan-950/40 dark:text-cyan-300',
  campaign: 'bg-fuchsia-50 text-fuchsia-700 dark:bg-fuchsia-950/40 dark:text-fuchsia-300',
  project: 'bg-orange-50 text-orange-700 dark:bg-orange-950/40 dark:text-orange-300',
  contact: 'bg-teal-50 text-teal-700 dark:bg-teal-950/40 dark:text-teal-300',
  task: 'bg-violet-50 text-violet-700 dark:bg-violet-950/40 dark:text-violet-300',
  notes: 'bg-indigo-50 text-indigo-700 dark:bg-indigo-950/40 dark:text-indigo-300',
  documents: 'bg-lime-50 text-lime-700 dark:bg-lime-950/40 dark:text-lime-300',
} as const

/**
 * Module colour for EDGES — the lead stat card's 3px top rule, which names the
 * module a stat row belongs to. Written out literally so Tailwind generates it,
 * and `!` because the card's `.rule-hair` (ledger.css, unlayered) colours every
 * side of its border and would otherwise win over a layered utility.
 */
export const entityEdge = {
  partner: 'border-t-cyan-600! dark:border-t-cyan-400!',
  campaign: 'border-t-fuchsia-600! dark:border-t-fuchsia-400!',
  project: 'border-t-orange-600! dark:border-t-orange-400!',
  contact: 'border-t-teal-600! dark:border-t-teal-400!',
  task: 'border-t-violet-600! dark:border-t-violet-400!',
  notes: 'border-t-indigo-600! dark:border-t-indigo-400!',
  documents: 'border-t-lime-600! dark:border-t-lime-400!',
} as const

/**
 * Module colour for ICONS on a sheet — the text half of `entity` (700 light /
 * 300 dark). The detail cards print their meta icons (dates, owner, channels,
 * created) in it so the card reads as that module's, not as grey scaffolding.
 */
export const entityIcon = {
  partner: 'text-cyan-700 dark:text-cyan-300',
  campaign: 'text-fuchsia-700 dark:text-fuchsia-300',
  project: 'text-orange-700 dark:text-orange-300',
  contact: 'text-teal-700 dark:text-teal-300',
  task: 'text-violet-700 dark:text-violet-300',
  notes: 'text-indigo-700 dark:text-indigo-300',
  documents: 'text-lime-700 dark:text-lime-300',
} as const

/**
 * Text colour per SEMANTIC tone, for an icon that names a status without a
 * badge: the stat cards' icon.
 *
 * Same colour families as the AppStatusChip badges (success green, warning
 * amber, error red, info sky, primary, neutral), so a card and the table row for
 * that status speak one colour. `danger` and `warn` take Ledger's alert/flash
 * INK, the step tuned to read as text.
 */
export const toneIcon = {
  neutral: 'text-surface-500 dark:text-surface-400',
  primary: 'text-primary-600 dark:text-primary-400',
  success: 'text-primary-600 dark:text-primary-400',
  warn: 'ledger-ink-flash',
  danger: 'ledger-ink-alert',
  info: 'text-sky-600 dark:text-sky-400',
} as const

/**
 * The same seven hues as a SOLID FILL, for a mark that carries no text.
 *
 * <strong>Why `entity` cannot be reused for this.</strong> Those are chip classes:
 * a tinted background plus a foreground for the label sitting on it. Put one on an
 * empty element and the foreground half is inert, leaving the `-50` tint alone —
 * which measures between 1.00 and 1.12 to 1 against the surfaces it lands on, in
 * both themes. WCAG 2.1 SC 1.4.11 asks 3 to 1 of a non-text element that carries
 * information, so at that point the hue is decoration and the reader is taking the
 * meaning from the label beside it.
 *
 * <strong>Why 600/400 rather than one weight.</strong> The ramps are talim's own
 * (main.css "talim divergence: the entity accents", after ledger.css collapsed
 * them): warm, desaturated, and darker at 600 than Tailwind's stock steps, so
 * `-600` on the white sheet measures 5.0 (lime, orange) to 8.1 (indigo) to 1,
 * and `-400` on the dark sheet 4.8 (indigo) to 6.7 (lime, orange). All seven
 * clear 3:1 both ways; tests/unit/ledger-entity-palette.test.ts measures it.
 *
 * The hue is the same one `entity` carries, deliberately — a dot in a filter and a
 * marker in the stream have to agree, or the control stops being a legend for it.
 */
export const entityDot = {
  partner: 'bg-cyan-600 dark:bg-cyan-400',
  campaign: 'bg-fuchsia-600 dark:bg-fuchsia-400',
  project: 'bg-orange-600 dark:bg-orange-400',
  contact: 'bg-teal-600 dark:bg-teal-400',
  task: 'bg-violet-600 dark:bg-violet-400',
  notes: 'bg-indigo-600 dark:bg-indigo-400',
  documents: 'bg-lime-600 dark:bg-lime-400',
} as const

/** Corner radius — Ledger is square (ledger.css zeroes every --radius-*). */
export const radius = '0px' as const

export type EntityKind = keyof typeof entity

/**
 * Categorical hues for charts, in a FIXED order — the entity dots' own hexes
 * (partner blue, task violet, contact teal, project orange, documents lime,
 * campaign fuchsia), so a chart sits in the same palette as the chips. They
 * identify members of one axis, not modules. Light is the `-600` step on the
 * white sheet, dark the `-400` step on the dark sheet.
 */
export const chartCategorical = {
  light: ['#316773', '#5f4383', '#29655c', '#a95924', '#62771d', '#7c3d74'],
  dark: ['#719aa2', '#937db2', '#6c988f', '#d49068', '#96a764', '#ae78a4'],
} as const
