<script setup lang="ts">
import { en } from '@nuxt/ui/locale'

// The empty-list wording of the PrimeVue Select / MultiSelect / AutoComplete
// these controls replaced ("No available options" for an empty list, "No
// results found" when a search matches nothing), in place of Nuxt UI's
// "No data" / "No matching data".
const locale = extendLocale(en, {
  messages: {
    selectMenu: { noData: 'No available options', noMatch: 'No results found' },
    inputMenu: { noData: 'No results found', noMatch: 'No results found' },
  },
})

// Prop defaults of the selection controls — props, not classes, so they
// cannot live in app.config.ts; the classes they pair with do.
// - `content`: PrimeVue drew the dropdown flush under the trigger and
//   left-aligned; Nuxt UI floats it 8px away and centres it (visible wherever
//   the dropdown is narrower than the trigger, as on UInputMenu).
// - `searchInput`: PrimeVue's filter box was a full bordered 37.5px field
//   whatever the trigger's size, with a 16px search icon 12px from its right
//   edge and no placeholder; Nuxt UI's is a borderless strip at the trigger's
//   size.
// A call site passing its own `content` or `:search-input="false"` replaces
// the default.
const selectContent = { side: 'bottom', align: 'start', sideOffset: 0, collisionPadding: 8 } as const
const themeProps = {
  select: { content: selectContent },
  selectMenu: {
    content: selectContent,
    searchInput: {
      placeholder: '',
      variant: 'outline',
      size: 'md',
      trailingIcon: 'i-lucide-search',
      ui: { base: 'pe-10', trailing: 'pe-3', trailingIcon: 'size-4 text-surface-400' },
    },
  },
  inputMenu: { content: selectContent },
} as const
</script>

<template>
  <!--
    UApp is Nuxt UI's required root: it provides the portal target that
    UModal / UPopover / UTooltip teleport into and hosts the toaster. Without it
    overlays render inline, clipped by their ancestors.
  -->
  <UApp
    :toaster="{
      position: 'top-right',
      // 20px from the top and right edges, the offset the app's toasts have
      // always had. The toaster's own compound variants only offer 16px, and
      // this is a position-variant override rather than a token, so it lives
      // here rather than in app.config.ts.
      ui: { viewport: 'top-5 right-5' },
      // No countdown bar: a Ledger toast is a sheet with a severity rule (see
      // app.config `toast`), not a timer. Nuxt UI renders one by default
      // (Toaster.vue's `progress` prop, forwarded to every Toast it renders);
      // set once here, toaster-wide, since it's a look, not a per-toast choice.
      progress: false,
    }"
    :locale="locale"
    :tooltip="{
      // PrimeVue's tooltip directive, which UTooltip replaces, showed on hover with
      // no delay; reka's provider default waits 700ms.
      delayDuration: 0,
    }"
  >
    <UTheme :props="themeProps">
      <NuxtLayout>
        <NuxtPage />
      </NuxtLayout>
      <!-- Host for `useAppConfirm()`. -->
      <AppConfirmDialog />
      <AppVersionBadge />
    </UTheme>
  </UApp>
</template>
