/**
 * Global stub for Nuxt Icon's `<Icon>`/`<UIcon>` component.
 *
 * `<UIcon>` replaced PrimeIcons' `<i class="pi …">` throughout the shared App*
 * components (AppCard, AppStatCard, AppSidebar, …) in the icon migration
 * (change 1.1). Nuxt Icon's real component calls `useNuxtApp()` in `setup()`
 * unconditionally, which throws "[nuxt] instance unavailable" the moment it is
 * rendered outside a booted Nuxt app — and dozens of existing unit tests mount
 * these App* components "for real" under plain `@vue/test-utils` `mount()`,
 * with no Nuxt app in sight. None of those tests assert anything about icons;
 * they broke on contact with a dependency they do not exercise.
 *
 * This is registered once, here, as a Vitest `setupFile`, by writing straight
 * into `@vue/test-utils`'s global `config.global.stubs` — so it applies to
 * EVERY mount in the suite, including `mountSuspended` (from
 * `@nuxt/test-utils/runtime`), which wraps the same `mount()` and reads the
 * same global `config`. It is not scoped to plain `mount()` alone. A test
 * that genuinely needs the real icon (or a real Nuxt app) must opt out
 * locally, e.g. `mountSuspended(Component, { global: { stubs: { UIcon:
 * false, Icon: false } } })`.
 */
import { config } from '@vue/test-utils'

config.global.stubs = {
  ...config.global.stubs,
  Icon: true,
  UIcon: true,
}
