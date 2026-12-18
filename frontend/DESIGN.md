---
name: Talim ERP — Ledger
description: A warm, squared, rule-driven record surface for the sadaqa SRM, one module of sadaqa_erp, in a single green identity colour.
---

# Talim ERP — Ledger

Sadaqa prints in **Ledger**, the design system of `sadaqa_erp/frontends/erp-web`
(see its `DESIGN.md`). This file is the talim edition: what we kept, and *Where
talim diverges*. The Ledger stylesheets and `Ledger*` components were copied
once (origin header: `sadaqa_erp/frontends/erp-web` @ `be50a83a`) and evolve here
independently.

## Overview

The app is dressed as a **printed record**, not a control panel. Structure comes
from ruled lines rather than containers; hierarchy from type weight and figure
size rather than colour; the page is a **desk** on which panels sit as
**sheets**. Zero radius, no shadows (except overlays), tabular figures.

Implementation:

- `app/assets/css/ledger.css` — primitives: warm surface ramp, green primary ramp, `--ledger-*` roles, Barlow, zeroed radius scale.
- `app/assets/css/ledger-ui.css` — the Nuxt UI adapter (`--ui-*` tokens pointed at the Ledger ramps).
- `layers/shared/components/ledger/` — `LedgerMetric`, `LedgerPageHead`, `LedgerStatement`, `LedgerTally`, `LedgerBreakdown`.
- `layers/shared/theme/tokens.ts` — derived hex literals for code that cannot read CSS variables (charts).

## Colors

**Neutrals are warm.** A taupe paper ramp (`--color-surface-*`), never cool grey.
Roles flip with the scheme: `--ledger-desk` (body), `--ledger-sheet` (panels,
true white), `--ledger-sheet-raised`, `--ledger-ink`, `--ledger-rule`,
`--ledger-rule-firm`. Dark mode keeps the desk/sheet relationship
(`#0f0e0d` desk, `#1b1917` sheet).

**One primary ramp — green.** `ledger.css` `:root` defines `--color-primary-50…950`
(OKLCH, hue 162). Buttons, hovers, links, focus rings and every action use
`primary`. A solid primary fill is step 700 in light (white on it 7:1+) and 400
in dark. Focus flips per scheme (`--ledger-focus`: 600 in light, 400 in dark)
to keep the 3:1 floor.

**Three colour jobs, and nothing else gets colour.**

1. **Action** — `primary`. Tailwind's `green` / `emerald` resolve to it, so a
   success button, a check icon and the primary action are the same colour.
2. **Judgement** — the semantic tones: `alert` (error, red), `flash` (warn,
   amber), success (the primary) and `info` (a desaturated sky). Status,
   priority, risk, severity.
3. **Which module** — the entity palette (`tokens.ts` `entity` / `entityDot`):
   partner blue, contact teal, campaign fuchsia, project orange, task violet,
   notes indigo, documents lime. Categorical, never a judgement: tags, types,
   feed markers, a detail header's icon, a list page's total. Seven distinct
   hues, all clear of the four semantic ones.

Charts take their hex from `tokens.ts`, which mirrors the same ramps.

## Typography

**Barlow Condensed** carries headings, small-caps labels and figures; **Barlow**
carries prose and controls (`--font-display`, `--font-body`), self-hosted from
`public/fonts`. No mono family; tabular figures align data.

Sizes are tokens, not arbitrary values. `main.css` `@theme` names the ramp:

| Token | Size | Job |
|---|---|---|
| `text-fig-lg` / `text-fig` | 44 / 40px | metric figures |
| `text-head` / `text-head-sm` | 34 / 28px | page masthead |
| `text-fig-sm` | 22px | tally figures |
| `text-lead` | 17px | section heads |
| `text-base` | 16px | large body |
| `text-sm` | 14px | row titles |
| `text-body` | 13px | prose, table cells |
| `text-xs` | 12px | metadata |
| `text-2xs` | 11px | small-caps labels |

Call sites never write `text-[11px]` / `[12px]` / `[14px]` / `[16px]`; use the step.

## Layout

Sections open with a ruled heading and close at the next one, so little needs a
bordered box. **Bands** (`LedgerMetric`, `LedgerTally`) are ruled cells whose
hairlines are the grid's own background showing through `gap: 1px`.

Rules come in three weights: 3px ink opens the document (page masthead), 2px ink
opens a section, 1px rule colour separates peers. Do not borrow a weight for emphasis.

## Elevation & Depth

No shadows. Every floating surface — select and dropdown menus, popovers,
tooltips, toasts, modals — draws a hairline rule and the one sanctioned lift,
`.ledger-overlay` (Nuxt UI's own ring is a box-shadow, which the Ledger zeroes).
A toast marks its severity with a 4px left rule in the semantic colour; a modal
lies over an ink scrim (`.ledger-scrim`). Otherwise depth is the desk/sheet step
and rule weight.

## Shapes

**Everything is square.** The radius scale is zeroed in `ledger.css`/`ledger-ui.css`,
and `ledger.css` squares even `rounded-full`. Call sites carry no `rounded-*`
(directional ones included) or `shadow-*`. A circle survives only where it is
the meaning — avatars, status and legend dots, timeline markers — and that
element opts back in with `ledger-round` (`rounded-full ledger-round`). Radios
and switches are round by ledger.css itself; the ratio dial is an SVG arc.
Chips, badges and severity marks are square.

## Components

- **Status is a soft badge, as in talim.** `AppStatusChip` renders `UBadge variant="soft"`: a square tag, a light tint of its colour, the label in that colour (tone → error / warning / success / info / primary / neutral; an `entity` accent paints categorical tags). Ledger's square marks are kept for attention and severity panels, the only place talim uses them.
- **Page head.** `AppPageHeader` is built on `LedgerPageHead` (`description` optional). Available but not yet used by pages, as are `LedgerBreakdown` and `LedgerTally`; pages title themselves through the topbar.
- **Stat cards.** `AppStatCard` is built on `LedgerMetric`: the label carries the card's `icon`, small and tile-less, in the `accent` entity ink.
- **Zero is not a value.** A count of nothing ("0", "0 B", "0%") is set back to surface-400 / dark 500 (still 3:1) and a note says what it means.
- **A failed figure is hatched.** `AppStatCard failed` hatches the figure through `LedgerMetric`'s unknown state. It never prints `0`.
- **Empty is a statement.** `AppEmptyState` (on `LedgerStatement`): left-aligned, no icon tile, one line. Its alignment lives in `LedgerStatement` (`text-left`); `ledger.css`'s `.app-empty` is a talim hook, inert here.
- **A failed read is not an empty one.** `AppFailedState` prints an alert statement (`role="status"`) with a retry — lists, panels, the dashboard, and a detail page whose read failed (a 404/403 still says "not found"). Never show "No X yet" when the request failed.
- **Every figure that can be acted on is a link.**

## Where talim diverges

- **One green ramp, no `data-brand`.** Sadaqa is a different app with the same
  brand as sadaqa_erp, so it uses `ledger.css`'s default green primary ramp (`:root`) and
  never sets `data-brand`. Guard: `tests/unit/ledger-theme.test.ts`.
- **Own shell, sadaqa's skin.** `AppShell`, `AppSidebar`, `AppTopbar` and the
  layouts stay sadaqa's; sadaqa's `AppModuleShell` and hub tiles do not come
  across. The shell wears sadaqa's skin so both products read as one brand:
  `AppSidebar` carries `.app-rail` (the deep green rail) with `.nav-item` links,
  `AppTopbar` carries `.app-topbar`, and main.css restyles the `<p>` section
  labels ledger.css's `<div>` rule misses. Guard: `tests/unit/shell-skin.test.ts`.
- **`app/app.config.ts` is structure only** — sizes, paddings, the `app-invalid`
  marker, behaviour such as `keepOpenOnOutsideClick`. Colour, radius and shadow
  live in the Ledger stylesheets. Guard: `ledger-theme.test.ts`.
- **Call sites are flat and on the text scale.** No radii or shadows; `rounded-full`
  only on true circles; `text-2xs` / `text-xs` / `text-sm` / `text-base`, no
  arbitrary sizes. Guard: `tests/unit/ledger-callsites.test.ts`.
- **Empty, failed figure, failed list** follow the statements above
  (`AppEmptyState`, `AppStatCard failed`, `AppFailedState`).
- **Status is a soft badge** (`AppStatusChip` on `UBadge variant="soft"`), matching sadaqa's tables; marks only for attention/severity.
- **Copied files evolve independently.** Edits so far: `LedgerStatement` body is
  optional, with a `dense` variant and explicit left alignment; `LedgerPageHead`
  `description` is optional; the rest are listed below and each carries a
  `talim divergence` note in place.
- **The entity palette survives.** `ledger.css` collapses Tailwind's ramps onto
  five families (campaign, task and notes became one plum; project became warn;
  documents became the primary). `main.css` re-authors blue, indigo, violet,
  fuchsia, orange and lime after it, in the same warm construction, so the seven
  module hues stay seven and clear of the semantic ones. Guard:
  `tests/unit/ledger-entity-palette.test.ts`. They tag data by module; they are
  not brand colours. See `layers/shared/theme/README.md`.
- **Contrast fixes** (`main.css` "talim divergence", measured by
  `tests/unit/ledger-contrast.test.ts`, light and dark): the solid primary is
  step 700 in light and its hover 90% (not 75%); the unchecked switch track is
  surface-400/500; a highlighted option or hovered row takes a primary tint and a
  3px focus-colour bar; the flash ink is amber-800 in light; the hollow status
  mark is surface-500; zero figures are surface-400/500.
- **One author per severity colour, and talim has an `info` hue.** Nuxt UI's
  colors plugin and `ledger-ui.css` both declared `--ui-color-*`, in an
  order-dependent race; `main.css` re-declares the light steps unlayered.
  `info` is ledger.css's sky, not the rule colour.
- **Overlays.** Toasts and modals draw the overlay edge too; toasts carry a
  severity rule; modals lie over an ink scrim.
- **Copied components.** `LedgerMetric` can print a small `icon` before its
  label (AppStatCard's entity icon) and announces a hatched figure as a
  `status`; `LedgerStatement` `alert` is a `status` region; zeros set back to
  surface-400/500; `isZeroFigure` reads "0 B" as zero.
- **Inert talim selectors.** `ledger.css` keeps its `.app-card`, `.app-page-head`, `.app-empty`, `.app-filterbar`, `.module-tile`
  and `data-brand` rules (copy, don't sync), marked `INERT IN TALIM`; no talim
  element carries those names (guard: `ledger-theme.test.ts`).

## Do's and Don'ts

**Do**

- Fix an off-palette control at its token — a `main.css` "talim divergence" block, or the copied Ledger file with a `talim divergence` note — not at the call site.
- Reach for a rule before a container.
- State what a zero or a failure means, in words.
- Use `primary` for actions, the semantic tones for judgements, the entity palette for which module a thing belongs to — and no colour for anything else.

**Don't**

- Add per-instance `:ui` overrides for colour or radius; `:ui` is for local markup hooks only.
- Set `data-brand`, or add a second brand ramp.
- Put colour, radius or shadow in `app.config.ts` — hex or Tailwind palette utility alike (`bg-primary-600`, `text-white`); it names colour only through semantic utilities (`border-default`, `text-muted`, `border-l-error`).
- Add radius, shadow or a gradient to make something stand out; use rule weight, the desk/sheet step, or figure size.
- Pin a focus colour at a call site.
- Print a failed source as `0` or as "No X yet".
- Use a raw palette colour (`bg-violet-500`) expecting stock Tailwind; those ramps are remapped in `ledger.css` and `main.css`. Reach for the `entity` / `entityDot` class strings instead.
