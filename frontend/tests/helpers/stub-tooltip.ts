/**
 * Global stub for Nuxt UI's `<UTooltip>`.
 *
 * The real tooltip reads the reka `TooltipProvider` that `<UApp>` supplies in
 * app.vue, and throws without it. No unit test mounts `<UApp>` — neither
 * plain `mount()` nor `mountSuspended`, which renders the component alone —
 * so every component carrying a tooltip would fail to mount. This stub renders
 * the trigger (its default slot) in place and keeps the props, so a test can
 * still assert WHICH element carries a tooltip and what it says through
 * `findComponent({ name: 'UTooltip' })`.
 *
 * Registered as a Vitest `setupFile` next to stub-icon.ts, into the same
 * global `config.global.stubs`. A test that needs the real one opts out with
 * `stubs: { UTooltip: false }` and mounts it inside a `TooltipProvider`.
 */
import { config } from '@vue/test-utils'
import { defineComponent } from 'vue'

const UTooltipStub = defineComponent({
  name: 'UTooltip',
  inheritAttrs: false,
  props: {
    text: { type: String, default: undefined },
    content: { type: Object, default: undefined },
    delayDuration: { type: Number, default: undefined },
    disabled: { type: Boolean, default: false },
  },
  // The trigger is always one element; rendering it as the root (rather than
  // a fragment) makes it the stub's own `element`.
  setup: (_props, { slots }) => () => slots.default?.()[0],
})

config.global.stubs = {
  ...config.global.stubs,
  UTooltip: UTooltipStub,
}
