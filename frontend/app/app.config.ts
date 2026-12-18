/**
 * Nuxt UI theme — component STRUCTURE only: density, spacing, sizes, layout
 * and behavioural defaults.
 *
 * Colour, radius and shadow are not decided here. ledger.css defines the
 * ramps (talim prints in the default green primary ramp) and ledger-ui.css
 * points Nuxt UI's semantic tokens (`--ui-bg`, `--ui-border`, `--ui-primary`,
 * `--ui-radius`, …) at them, so every control renders in the module's Ledger
 * colours through Nuxt UI's own defaults. A colour class here would beat
 * those tokens, so a change to the ramps in ledger.css would stop reaching
 * that control — tests/unit/ledger-theme.test.ts guards that, hex and
 * Tailwind palette utilities (`bg-primary-600`, `text-white`) alike. Colour is
 * named only through Nuxt UI's semantic utilities (`border-default`,
 * `border-l-error`, `text-muted`).
 *
 * Where a real 1px `border` replaces Nuxt UI's inset `ring` (it adds to the
 * box, which is what keeps the field heights the app's forms were laid out
 * against), the border names a SEMANTIC token (`border-accented`,
 * `border-error`, `border-default`): a bare `border` would otherwise paint in
 * `currentColor`.
 */

/**
 * Shared field of UInput, UTextarea, UInputNumber, UInputMenu and the select
 * triggers.
 *
 * Put on the `outline` variant, not on `slots.base`: the theme's own
 * `variant.outline` (`ring ring-inset ring-accented …`) is composed AFTER
 * `slots.base`, so only a class on that same variant wins the tailwind-merge
 * conflict. `ring-0 border` swaps the inset ring for a real 1px border; the
 * theme's `focus-visible:ring-2 ring-primary` still draws focus.
 */
const fieldOutline = 'ring-0 border border-accented resize-none focus:outline-none'

/**
 * Field density. Every field is 13px whatever its `size`; `leading-[1.5]`
 * gives the 19.5px line that makes the default field 38px tall and the small
 * one 34px.
 */
const fieldSizes = {
  sm: {
    base: 'px-2.5 py-1.5 text-[0.8125rem] leading-[1.5]',
    leading: 'ps-3',
    leadingIcon: 'size-3.5',
    trailingIcon: 'size-3.5',
  },
  md: {
    base: 'px-3 py-2 text-[0.8125rem] leading-[1.5]',
    leading: 'ps-3',
    leadingIcon: 'size-3.5',
    trailingIcon: 'size-3.5',
  },
}

/**
 * Compound overrides every field needs, each cancelling a theme compound
 * composed after the variants above:
 * - `fixed: false` → the theme bumps text to `md:text-sm` from the `md`
 *   breakpoint up (its iOS no-zoom trick); fields stay 13px at every width.
 * - `highlight` + `error` → how a call site says "invalid"
 *   (`:color="e ? 'error' : undefined" :highlight="e"`). The theme draws an
 *   inset error ring; here it is the field's own border in the error token.
 * - `outline` → the theme's `focus-visible:outline-3` focus halo.
 *
 * The invalid compound also stamps `app-invalid` on the field, one element per
 * field: the forms' scroll-to-first-problem and PartnerForm's per-section
 * issue count find invalid fields by that class.
 */
const fieldCompounds = [
  {
    fixed: false,
    size: ['sm', 'md'] as ('sm' | 'md')[],
    class: 'md:text-[0.8125rem]',
  },
  {
    color: 'error' as const,
    highlight: true,
    class: 'app-invalid ring-0 border-error',
  },
  {
    variant: 'outline' as const,
    class: 'focus-visible:outline-none',
  },
]

/**
 * Trigger density of USelect / USelectMenu. The label is padded like a field
 * and ends where a fixed 40px chevron zone starts, so the right padding is
 * that zone plus the label's own padding. `--app-select-chevron` sizes the
 * second chevron main.css draws next to the clear button.
 */
const selectSizes = {
  sm: {
    base: 'px-2.5 py-1.5 text-[0.8125rem] leading-[1.5] gap-1.5',
    trailing: 'pe-0 [--app-select-chevron:0.875rem]',
    trailingIcon: 'size-3.5 mx-[13px]',
    // Option icons at 16px beside 13px labels (Nuxt UI's md would give 20px).
    itemLeadingIcon: 'size-4',
  },
  md: {
    base: 'px-3 py-2 text-[0.8125rem] leading-[1.5] gap-1.5',
    trailing: 'pe-0 [--app-select-chevron:1rem]',
    trailingIcon: 'size-4 mx-3',
    itemLeadingIcon: 'size-4',
  },
}

/**
 * Every floating surface draws its own edge: ledger.css zeroes Tailwind
 * shadows, and Nuxt UI's overlay ring is a box-shadow, so without this a
 * dropdown, calendar, menu, toast or modal over a white sheet has no edge at
 * all. A rule plus `.ledger-overlay`, the one lift the Ledger allows.
 */
const overlayEdge = 'border border-default ledger-overlay'

/**
 * The dropdown: at least as wide as the trigger and wider when an option's
 * label needs it (options never wrap). The list scrolls past 224px.
 */
const selectContent = `w-max max-w-[95vw] ${overlayEdge}`

const selectItem = 'items-center'

const selectItemDensity = 'px-3 py-1.5 gap-2 text-[0.8125rem] leading-[1.5]'

/** Empty list row — start-aligned, inside the list's 4px padding. */
const selectEmpty = 'm-1 px-3 py-2 text-base leading-[1.5] text-start'

/**
 * Compounds shared by the three selection controls: the field ones and the
 * right padding that keeps the label clear of the chevron zone — 16px more
 * while the clear button is showing.
 */
const selectCompounds = [
  ...fieldCompounds,
  { trailing: true, size: 'sm' as const, class: 'pe-[50px] has-[[data-slot=trailingClear]]:pe-[66px]' },
  { trailing: true, size: 'md' as const, class: 'pe-[52px] has-[[data-slot=trailingClear]]:pe-[68px]' },
]

/**
 * Slots all three selection controls share.
 * - `trailingClear`: a bare 16px icon with no button box — `size-auto`
 *   undoes the app button's fixed 32px icon-only square and `border-0` its
 *   1px border.
 * - `viewport` / `group`: the 224px list and its 4px padding, 2px row gap.
 */
const selectListSlots = {
  trailingClear: 'size-auto p-0 border-0 [&>[data-slot=leadingIcon]]:size-4',
  viewport: 'max-h-56',
  group: 'p-1 flex flex-col gap-0.5',
}

/**
 * Shared slots of USelect and USelectMenu. `app-select-trailing` lets
 * main.css draw the chevron back next to the clear button — Nuxt UI shows
 * one or the other.
 */
const selectSlots = {
  ...selectListSlots,
  trailing: 'app-select-trailing',
  content: selectContent,
  item: selectItem,
}

export default defineAppConfig({
  ui: {
    // Nuxt UI's `primary` is the app's primary ramp (ledger.css's default
    // green — Talim ERP is one talim module, so it never sets `data-brand`) and
    // its `neutral` the warm surface ramp, both from ledger.css.
    // `info` names ledger.css's sky ramp (the plugin needs a ramp for the dark
    // 400 step); main.css pins the light steps so the plugin and ledger-ui.css
    // cannot disagree on them.
    colors: {
      primary: 'primary',
      info: 'sky',
      neutral: 'surface',
    },

    /**
     * Button. Every labelled button is 13px with 6px/12px padding whatever
     * its `size`, so a single `sm` default sets that density app-wide.
     */
    button: {
      slots: {
        // `border border-transparent`: a 1px box on every button, so solid,
        // ghost and outline buttons line up at the same height.
        // A disabled or loading button dims to 0.6.
        base: 'font-semibold border border-transparent disabled:opacity-60 aria-disabled:opacity-60',
        leadingIcon: 'shrink-0',
        trailingIcon: 'shrink-0',
      },
      // The theme's `size` variant is composed AFTER `slots.base`, so density
      // lives on the `sm` variant itself to win the tailwind-merge conflict.
      variants: {
        size: {
          sm: {
            base: 'gap-1.5 text-[0.8125rem] px-3 py-1.5',
            leadingIcon: 'size-3.5',
            trailingIcon: 'size-3.5',
          },
        },
      },
      compoundVariants: [
        // An icon-only `sm` button is a fixed 32×32 square with its icon
        // centred.
        {
          size: 'sm',
          square: true,
          class: { base: 'size-8 p-0 justify-center' },
        },
        // The loading spinner occupies `leadingIcon`, which `sm` pins to
        // 14px; the spinner stays at 16px.
        {
          loading: true,
          leading: true,
          class: { leadingIcon: 'size-4' },
        },
      ],
      defaultVariants: {
        size: 'sm',
      },
    },

    /**
     * Toast — 12px padding, 18px top-aligned icon, 13px title, 12px body.
     * A floating surface like the menus (`overlayEdge`), and its severity is a
     * 4px left rule in the colour's semantic token — the ring that carried it
     * is a box-shadow, which the Ledger zeroes.
     */
    toast: {
      slots: {
        root: `p-3 gap-2 ${overlayEdge}`,
        icon: 'size-[18px] shrink-0',
        title: 'text-[13px] font-semibold leading-[19.5px]',
        description: 'text-[12px] font-normal leading-[18px]',
        // 28px close button with a 16px icon; Toast renders it as a UButton
        // this slot has to resize.
        close: 'size-7 p-0 [&_.iconify]:size-4',
      },
      variants: {
        // 8px title→description gap (the theme's default is 4px).
        title: {
          true: { description: 'mt-2' },
        },
        color: {
          primary: { root: 'border-l-4 border-l-primary' },
          success: { root: 'border-l-4 border-l-success' },
          info: { root: 'border-l-4 border-l-info' },
          warning: { root: 'border-l-4 border-l-warning' },
          error: { root: 'border-l-4 border-l-error' },
          neutral: { root: 'border-l-4 border-l-inverted' },
        },
      },
    },

    // Viewport sizing lives here; the offset is on `<UApp :toaster>` in app.vue.
    toaster: {
      slots: {
        viewport: 'sm:w-[400px]',
      },
    },

    /**
     * Table (AppDataTable, on UTable). The header/body boundary and the row
     * dividers are real `border-bottom`s on the cells: UTable's own
     * `separator` row is absolutely positioned with no `top` and never
     * reliably painted, and its `tbody` `divide-y` puts the line on the row
     * instead of the cell, which changes the row height.
     *
     * Body cells carry `text-base` and wrap (`whitespace-normal`): every table
     * sets its own cell sizes and relies on long content wrapping rather than
     * widening the table.
     */
    table: {
      slots: {
        root: 'relative overflow-auto',
        base: 'min-w-full',
        separator: 'hidden',
        th: 'px-4 py-3 text-left text-[0.6875rem] font-semibold uppercase tracking-[0.04em] whitespace-normal border-b border-default',
        tbody: 'divide-y-0 [&>tr:last-child>td]:border-b-0',
        // `data-[selectable=true]` is UTable's marker for a row with an
        // `onSelect` handler — the clickable rows.
        tr: 'transition-colors duration-[120ms] data-[selectable=true]:cursor-pointer',
        td: 'px-4 py-3 text-base whitespace-normal border-b border-default',
        empty: 'px-4 py-3 text-center',
        loading: 'py-6 text-center',
      },
    },

    /**
     * Pagination (AppPaginator / AppPager, on UPagination): 28px nav and page
     * buttons with no border. `!` because the button's own `sm` density
     * would otherwise win.
     */
    pagination: {
      slots: {
        list: 'flex items-center gap-1',
        first: '!size-7 !min-w-0 !p-0 !border-0 text-xs font-normal',
        prev: '!size-7 !min-w-0 !p-0 !border-0 text-xs font-normal',
        item: '!size-7 !min-w-0 !p-0 !border-0 text-xs font-normal',
        next: '!size-7 !min-w-0 !p-0 !border-0 text-xs font-normal',
        last: '!size-7 !min-w-0 !p-0 !border-0 text-xs font-normal',
      },
    },

    /**
     * Tabs (UTabs, `variant="link"`) — the detail-page tab strips: a framed
     * container, column-header typography on the labels (uppercase 0.6875rem
     * 600, 0.625rem 1rem), a list that scrolls sideways when the tabs
     * overflow, and padded panels. Density sits on the `md` size variant,
     * which beats `slots.trigger`.
     */
    tabs: {
      slots: {
        root: 'gap-0 border border-default bg-default overflow-hidden',
        list: 'p-0 overflow-x-auto',
        trigger: 'shrink-0 font-semibold uppercase tracking-[0.04em]',
        content: 'px-[1.125rem] pt-[0.875rem] pb-[1.125rem]',
      },
      variants: {
        size: {
          md: { trigger: 'px-4 py-2.5 text-[0.6875rem] gap-1.5' },
        },
      },
    },

    /**
     * Timeline (UTimeline) — the audit trails. Each entry draws its own
     * marker in the `#indicator` slot, so UTimeline's avatar chrome is taken
     * off (`bg-transparent ring-0 size-auto`); the connector meets the marker
     * with no gap and the content sits 1rem from it.
     */
    timeline: {
      slots: {
        item: 'gap-4',
        container: 'gap-0',
        indicator: 'bg-transparent ring-0 size-auto',
      },
    },

    /**
     * Accordion (UAccordion) — the assessment-criteria catalogue: a divider
     * under every panel (the last one too), a 1.125rem padded header and a
     * 0 1.125rem 1.125rem body.
     */
    accordion: {
      slots: {
        item: 'last:border-b',
        trigger: 'p-[1.125rem] font-semibold',
        trailingIcon: 'size-3.5',
        body: 'px-[1.125rem] pb-[1.125rem]',
      },
    },

    /**
     * Tag input (UInputTags — the contact form's additional emails and
     * phones). The same field as `input`, including the invalid compound's
     * `app-invalid`; focus reads through `has-focus` since the field wraps
     * the text input. Chips are 13px.
     */
    inputTags: {
      variants: {
        size: {
          md: {
            base: fieldSizes.md.base,
            item: 'text-[0.8125rem] leading-[1.5] px-2 py-0',
          },
        },
        variant: {
          outline: 'ring-0 border border-accented',
        },
      },
      compoundVariants: [
        ...fieldCompounds,
        { variant: 'outline' as const, class: 'has-focus-visible:outline-none' },
      ],
    },

    /**
     * Input (UInput). The search box in AppFilterBar is the only `sm` field
     * with a leading icon: its text is padded 40px clear of the 14px icon
     * (`ps-10`, replacing the theme's `ps-8`).
     */
    input: {
      slots: {
        leadingIcon: 'shrink-0',
        trailingIcon: 'shrink-0',
      },
      variants: {
        size: fieldSizes,
        variant: { outline: fieldOutline },
      },
      compoundVariants: [
        ...fieldCompounds,
        { leading: true, size: 'sm' as const, class: 'ps-10' },
      ],
    },

    /**
     * Number field (UInputNumber) — the same field as `input`, left-aligned:
     * the theme centres the text between +/- buttons no call site shows.
     */
    inputNumber: {
      variants: {
        size: { sm: fieldSizes.sm.base, md: fieldSizes.md.base },
        variant: { outline: fieldOutline },
        orientation: { horizontal: { base: 'text-start' } },
      },
      compoundVariants: fieldCompounds,
    },

    /** Switch (USwitch): a 2.5rem × 1.5rem track with a 1rem thumb inset 4px. */
    switch: {
      variants: {
        size: {
          md: {
            base: 'w-10 h-6 border-4',
            container: 'h-6',
            thumb: 'size-4 data-[state=checked]:translate-x-4 data-[state=checked]:rtl:-translate-x-4',
          },
        },
      },
    },

    /** Checkbox (UCheckbox): a 1.25rem box. */
    checkbox: {
      variants: {
        size: { md: { base: 'size-5', container: 'h-5' } },
      },
    },

    /**
     * Textarea (UTextarea) — the same field as `input`. Its height comes from
     * `rows` alone and it never shows a resize grip, since every textarea in
     * the app auto-resizes.
     */
    textarea: {
      variants: {
        size: fieldSizes,
        variant: { outline: fieldOutline },
      },
      compoundVariants: fieldCompounds,
    },

    /** Select (USelect) — a single choice without search or clear. */
    select: {
      slots: {
        ...selectSlots,
        content: `${selectContent} min-w-(--reka-select-trigger-width) max-h-(--reka-select-content-available-height)`,
      },
      variants: {
        size: {
          sm: { ...selectSizes.sm, item: selectItemDensity },
          md: { ...selectSizes.md, item: selectItemDensity },
        },
        variant: { outline: fieldOutline },
      },
      compoundVariants: selectCompounds,
    },

    /**
     * Select menu (USelectMenu) — a select with search or clear, and the
     * multi-select (`multiple`). The search box is a UInput whose look comes
     * from the `searchInput` default set on `<UTheme>` in app.vue, inset
     * 8px 16px 4px at the top of the dropdown.
     */
    selectMenu: {
      slots: {
        ...selectSlots,
        content: `${selectContent} min-w-(--reka-combobox-trigger-width) max-h-(--reka-combobox-content-available-height)`,
        empty: selectEmpty,
        input: 'mx-4 mt-2 mb-1 border-b-0',
      },
      variants: {
        size: {
          sm: { ...selectSizes.sm, item: selectItemDensity, empty: selectEmpty },
          md: { ...selectSizes.md, item: selectItemDensity, empty: selectEmpty },
        },
        variant: { outline: fieldOutline },
      },
      compoundVariants: selectCompounds,
    },

    /**
     * Input menu (UInputMenu) — an autocomplete with a separate dropdown
     * button on its right, drawn here as a 37.7px trailing zone whose left
     * border is the divider. The field's text stops 12px short of it. The
     * dropdown is at least as wide as the text field (not the button) and
     * grows to fit a wider row; option markup comes from the call site's
     * `#item` slot.
     *
     * `multiple: false` re-states the field border: the theme's own
     * single-value base sets `border-0`, composed after the `outline` variant.
     */
    inputMenu: {
      slots: {
        trailing: 'pe-0 w-[37.7px] justify-center border border-accented',
        trailingIcon: 'size-4',
        ...selectListSlots,
        content: `${selectContent} min-w-[calc(var(--reka-combobox-trigger-width)-36.7px)] max-h-(--reka-combobox-content-available-height)`,
        empty: selectEmpty,
        item: selectItem,
      },
      variants: {
        size: {
          sm: {
            base: 'px-2.5 py-1.5 text-[0.8125rem] leading-[1.5]',
            trailing: 'pe-0',
            trailingIcon: 'size-4',
            item: 'px-3 py-2 gap-2 text-[0.8125rem] leading-[1.5]',
            itemLeadingIcon: 'size-4',
            empty: selectEmpty,
          },
          md: {
            base: 'px-3 py-2 text-[0.8125rem] leading-[1.5]',
            trailing: 'pe-0',
            trailingIcon: 'size-4',
            item: 'px-3 py-2 gap-2 text-[0.8125rem] leading-[1.5]',
            itemLeadingIcon: 'size-4',
            empty: selectEmpty,
          },
        },
        variant: { outline: fieldOutline },
        multiple: {
          false: { base: fieldOutline },
        },
      },
      compoundVariants: [
        ...fieldCompounds,
        { trailing: true, size: 'sm' as const, class: 'pe-[48px]' },
        { trailing: true, size: 'md' as const, class: 'pe-[50px]' },
      ],
    },

    /**
     * Alert (UAlert) — call sites use `variant="subtle"` with
     * `color="warning"` or `color="error"`. 16px medium text on a unitless 1.5
     * line, so markup passed in `#description` at its own size keeps a
     * proportional line; centred against the close button.
     */
    alert: {
      slots: {
        root: 'px-3 py-2 gap-2',
        description: 'text-base font-medium leading-[1.5] opacity-100',
        // 28px close button with a 16px icon; it is a `sm` UButton, which
        // this slot has to shrink.
        close: 'size-7 p-0 [&_.iconify]:size-4',
      },
      variants: {
        orientation: {
          vertical: { root: 'items-center' },
        },
      },
    },

    /**
     * Modal (UModal). 20px header padding with the body and footer sharing
     * its sides. Each padding carries its `sm:` twin, because the theme's own
     * `sm:px-6` / `sm:p-6` would otherwise win from the `sm` breakpoint up.
     * The sheet draws its own edge (`overlayEdge`) and lies over the ink
     * scrim (`ledger-scrim`, main.css) AppConfirmDialog uses: the theme's
     * `bg-elevated/75` is the desk's own taupe and barely separates the page.
     */
    modal: {
      slots: {
        content: `divide-y-0 ${overlayEdge}`,
        header: 'px-5 pt-5 pb-3 sm:px-5 min-h-0',
        title: 'text-base font-semibold',
        body: 'px-5 py-2 sm:px-5 sm:py-2',
        footer: 'px-5 pt-3 pb-5 sm:px-5 justify-end gap-2',
      },
      variants: {
        overlay: {
          true: { overlay: 'ledger-scrim' },
        },
      },
    },

    /**
     * Popover (UPopover). `p-3` is the content padding the panels (filters,
     * reason fields, notifications) were written against; they carry none of
     * their own. Content is capped to the space reka measures around the
     * trigger and scrolls, so a tall panel opened low on the page keeps its
     * last control reachable.
     */
    popover: {
      slots: { content: `p-3 max-h-(--reka-popover-content-available-height) overflow-y-auto ${overlayEdge}` },
    },

    /**
     * Dropdown menu (UDropdownMenu): 13px items. The density sits on the `md`
     * size variant, which the theme composes after `slots.item`.
     */
    dropdownMenu: {
      slots: { content: overlayEdge },
      variants: {
        size: { md: { item: 'text-[0.8125rem] px-3 py-2', itemLeadingIcon: 'size-3.5 self-center' } },
      },
    },

    /**
     * Tooltip (UTooltip). WRAPS at 12.5rem: several tooltips are a whole
     * sentence (why an action is unavailable), which the theme's fixed `h-6`
     * and truncated text would cut off mid-word.
     */
    tooltip: {
      slots: {
        content: `h-auto max-w-[12.5rem] text-xs px-2 py-1 ${overlayEdge}`,
        text: 'whitespace-normal',
      },
    },

    /**
     * Separator (USeparator). Every usage sits between list rows, where the
     * line must add no height: `relative` + an absolutely positioned border at
     * the top keeps a long list's row positions from drifting 1px per row.
     */
    separator: {
      slots: {
        root: 'relative',
      },
      compoundVariants: [
        {
          orientation: 'horizontal' as const,
          class: { border: 'absolute inset-x-0 top-0' },
        },
      ],
    },
  },
})
