# Talim Design Theme

Talim prints in Ledger (see `frontend/DESIGN.md`). Every new page or component uses the primitives in `layers/shared/components/` and the tokens here, not inline styles.

## Sources of truth

| File | Purpose |
|------|---------|
| `app/assets/css/ledger.css` | Primitives: warm `--color-surface-*` ramp (light at `:root`, dark at `:root.dark`), the green `--color-primary-*` ramp, `--ledger-*` roles, Barlow, the zeroed `--radius-*` scale. Copied from sadaqa; sadaqa evolves it independently. |
| `app/assets/css/ledger-ui.css` | The Nuxt UI adapter: `--ui-bg`, `--ui-text-*`, `--ui-border-*`, `--ui-radius` and severities pointed at the Ledger ramps. |
| `app/assets/css/main.css` `@theme` | Fallback literals so Tailwind GENERATES the `primary-*` / `surface-*` utilities (the same light Ledger values), plus the named text sizes (`--text-2xs` ...). Live values come from `ledger.css`. |
| `app/assets/css/main.css` "talim divergence" blocks | Where talim departs from the copied files: the seven entity ramps, `--ui-primary` at step 700, one author for the severity ramps (`info` = sky), the modal scrim, the switch track, the highlighted option / hovered row, the flash ink, the status marks. Measured by `tests/unit/ledger-contrast.test.ts` and `ledger-entity-palette.test.ts`. |
| `app/app.config.ts` | Nuxt UI component STRUCTURE only: density, spacing, sizes, the `app-invalid` marker, behaviour such as `keepOpenOnOutsideClick`. No colour, radius or shadow (guard: `tests/unit/ledger-theme.test.ts`). |
| `tokens.ts` | Raw hex for TS-only consumers (charts, PDFs, inline `:style`). Derived: keep matching `ledger.css`. |

## Changing the primary colour

Edit the `--color-primary-50 ... 950` ramp in the `:root` block of `ledger.css`.
Tailwind utilities and every Nuxt UI component follow, dark mode included. Then
update `tokens.ts` to the same values (it cannot read CSS variables) and the
fallback literals in `main.css` `@theme`.

Sadaqa is one module of sadaqa_erp: it never sets `data-brand`, and there is no
per-section colour. `primary` is the one action colour; other colours appear
only where they mean something (status, severity, charts, module tags).

## Surfaces, radius, shadows

- Warm paper ramp: desk `surface-50`, sheet `surface-0`, rules `surface-200`/`300`, ink `surface-900`. In dark, `surface-800` is the sheet and `surface-900` the desk. Prefer the `--ledger-*` roles in CSS and `bg-surface-0 dark:bg-surface-800` in templates.
- Radius is zero everywhere; call sites carry no `rounded-*` (directional ones included) or `shadow-*`. A circle is drawn only where it is the meaning — a person, a status or legend dot, a timeline marker — and that element carries `rounded-full ledger-round`: ledger.css squares every bare `rounded-full`, and `.ledger-round` is the opt-in back (guard: `tests/unit/ledger-callsites.test.ts`, per element).
- Text uses the named scale (`text-2xs` 11px, `text-xs`, `text-sm`, `text-base`), never `text-[11px]` and friends.

## Two colour axes — pick the right one

Every tinted chip, badge and stat card answers to ONE of these. Mixing them is
the mistake this section exists to prevent.

| | `Tone` (semantic) | `entity` (module) |
|---|---|---|
| **Means** | how good is this | which part of the app is this |
| **Values** | primary · success · warn · danger · info · neutral | partner · campaign · project · contact · task · notes · documents |
| **Use for** | status, priority, risk, exception flags | tags, types, languages, plain facts, a detail header's identity icon |
| **Lives in** | `AppStatusChip` / `AppStatCard` `tone` prop | `tokens.ts` → `entity`, passed as `accent` |

**The test: does the value have a BAD option?** "Cancelled" does — semantic.
"Turkish" does not — module colour.

Getting it backwards is how a "Contacts: 71" card ends up red and reads as an
alarm, and how `danger` comes to mean two incompatible things.

### The module palette

```
project  orange    50°     documents lime    122°     contact   teal     183°
partner  cyan     214°     notes     indigo  282°     task      violet   302°
campaign fuchsia  332°
```

OKLCH hues of each ramp's 500 base. `ledger.css` collapses Tailwind's ramps onto
five families (fuchsia, violet and indigo into one plum; orange into amber; lime
into the primary), so `main.css` re-authors these six after it, in the same warm,
desaturated construction; teal is ledger.css's own.

One key per module in the navigation. None of these is red (29°), amber (76°),
the primary green (151°) or sky (238°) — those keep meaning only what they mean
as tones. `tests/unit/ledger-entity-palette.test.ts` keeps the seven distinct
(15°+ apart), off the semantic hues, and at contrast: `entityDot` 600 on the
white sheet 5.0–8.1:1 and 400 on the dark sheet 4.8–6.7:1; chip labels 5.3:1 or
more.

Near-neighbours to know about, worst first:

- **indigo** (notes, 282°) sits 20° from violet (task, 302°). It works only
  because a notes-module chip tints data inside the notes module, where task
  chips do not appear. Put the two side by side and they read as one family.
- **cyan** (partner, 214°) sits 24° before sky (238°) = `info`.
- **orange** (project, 50°) sits between red (29°) and amber (76°) = `warn`.
- **teal** (contact, 183°) sits 32° past the primary green (151°).
- **lime** (documents, 122°) has the widest berth of any hue here — 46° from
  amber, 37° from green.

It does two jobs. On a surface **mixing** modules — the `/notes` feed — the hue
says which one. On a surface that is **entirely** one module, every
informational chip takes that module's colour, so a task tag is violet on the
tasks list, in the task detail, and inside the tasks panel embedded in a partner
page — where it usefully says "this is task data" on a page that is not about
tasks.

Expect the same value to differ by page: "Turkish" is blue in a partner's
languages and teal in a contact's, because the colour reports the module rather
than the word.

**A detail header's identity icon takes it too**, so a page announces which part
of the app you are in before you read a word. It still DESATURATES to grey for a
marked record — suspended, archived, paused, inactive — which is the semantic
signal and the detail's analog of the row-dimming the lists use. The module
colour is only what it desaturates from; the two do not conflict.

**A list page's total names its module too**: `AppStatCard` prints its `icon`
beside the label in the `accent`'s ink (no tile, no tint), so pass
`entity.<module>` as `accent` on the first card.

**Avatars showing a PERSON keep the brand tint.** Initials in a note, a contact
row or the team directory represent someone, not a module, and there is no module
whose colour they could take.

**A new module takes a hue when it enters the navigation**, not when it first
needs a chip. The palette is a fixed circle that has to be divided; choosing the
last hues under pressure, with only the crowded gaps left, is worse than choosing
them while the whole circle is in view. `notes` and `documents` were both
assigned before either had a chip to tint.

**Free hues left: cyan (~210°) and rose-pink (~0°)** — both wedged between hues
already spoken for. An eighth module means accepting a crowded neighbour or
reworking the set.

**Adding one** is a line in `tokens.ts` (`entity` and `entityDot`) plus, unless
the ramp is one `main.css` already re-authors, a ramp in `main.css`'s entity
block — otherwise it inherits ledger.css's collapse and repeats an existing hue.
The palette test fails until it is distinct. Tailwind scans `tokens.ts` and
emits the classes it finds there, so no template needs to mention them.

### Removed: rating / risk / status

`tokens.ts` used to carry `rating`, `risk` and `status` blocks ported from
the old Next.js app as `{ fg, bg }` hex, expanded into `.rating-*` utility classes
in `main.css` with a working `.dark` override. They were deleted with zero
consumers: the app standardised on `AppStatusChip` and never came back. Do not
reintroduce the hex-plus-CSS shape — a class string is consumed where it is
declared, while hex has to be mirrored into `main.css` by hand and kept in step.

## Dark mode

`colorMode.preference` is `system`; the `AppTopbar` toggle overrides it and the
choice persists. Dark is authored in `ledger.css` (`:root.dark`): the surface
ramp is re-ordered, `--ledger-focus` steps up to `primary-400`, and Nuxt UI
follows through `ledger-ui.css`.

## Sidebar shell — talim-specific

Unlike `sadaqa_erp_frontend`, sadaqa keeps a persistent sidebar shell
(`AppShell` / `AppSidebar` / `AppTopbar`). It follows the surface tokens like
everything else — `bg-surface-0 dark:bg-surface-800` — one step off the body.
It is NOT a fixed navy chrome. Keep the structure; colour it from tokens.

## Component primitives — USE THESE

Found in `layers/shared/components/`. Don't re-invent them.

| Component | When to use |
|-----------|-------------|
| `<AppCard>` | Container for sectioned content (use `flush` for tables) |
| `<AppFilterBar>` | Search input + filter slots + reset button |
| `<AppEmptyState>` | DataTable empty + "not found" + coming-soon states (a left-aligned statement, on `LedgerStatement`) |
| `<AppFailedState>` | A read that did not come back: an alert statement (`role="status"`) with a retry. Never "No X yet" for a failure |
| `<AppStatCard>` | Metric tiles, on `LedgerMetric`: label (with the `icon` in the `accent` ink) → figure; `tone` inks act-on-me counts; `failed` hatches the figure. `variant` is accepted but draws nothing |
| `<AppStatusChip>` | A status as a printed mark + small-caps label (`tone`), or a module tag (`accent`) |
| `<AppSelectButton>` | Segmented single choice, as Ledger chips (the pressed one ink-filled) |

**Available, not yet used by pages:** `AppPageHeader` (on `LedgerPageHead`),
`LedgerBreakdown` and `LedgerTally`. Pages still title
themselves through the topbar (`definePageMeta` `title`/`subtitle`).

## Formatters — USE THESE

`useAppFormatters()` (`layers/shared/composables`) centralises date / relative-time /
currency / initials formatting. Talim ERP uses **en-AU** locale and **AUD** default
currency (not sadaqa's en-AU / AUD). Thin auto-imported wrappers live in
`layers/shared/utils/formatters.ts` for template expressions that can't
destructure a composable.
