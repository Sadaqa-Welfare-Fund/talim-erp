<script setup lang="ts">
/**
 * AppConfirmDialog — the app-wide host for `useAppConfirm()`, on UModal.
 *
 * The header names the action and the body is the copy alone at the app's body
 * type scale — no glyph, as before. Buttons translate PrimeVue's severity/text
 * vocabulary onto Nuxt UI's color/variant.
 *
 * Sized as the PrimeVue (Aura) dialog this replaces: 448px wide, square and
 * flat under the Ledger, danger = red, warn (MoU) = orange — Aura's own warn
 * colour, not amber/yellow. Nuxt UI's `warning` semantic token is amber, so the
 * accept button's colour classes are computed here per severity rather than
 * left to a `color` prop, and applied via `:ui`/classes on this wrapper's own
 * UModal/UButtons (allowed for a shared App* component).
 */
import { acceptConfirm, confirmStore, dismissConfirm, rejectConfirm } from '../composables/useAppConfirm'
import { keepOpenOnOutsideClick } from '../utils/overlays'

const options = computed(() => confirmStore.options)

/** PrimeVue severity vocabulary → the accept button's own utility classes. */
// PrimeVue's own buttons carry a 1px border — transparent for the text/cancel
// button, the SAME colour as the fill for the accept button — without it, both
// buttons measure a few px narrower than the Aura originals.
const ACCEPT_SEVERITY_CLASS: Record<string, string> = {
  danger: 'bg-[#ef4444] text-white border-[#ef4444] hover:bg-[#ef4444]/90 dark:bg-[#f87171] dark:text-[#450a0a] dark:border-[#f87171] dark:hover:bg-[#f87171]/90',
  error: 'bg-[#ef4444] text-white border-[#ef4444] hover:bg-[#ef4444]/90 dark:bg-[#f87171] dark:text-[#450a0a] dark:border-[#f87171] dark:hover:bg-[#f87171]/90',
  warn: 'bg-[#f97316] text-white border-[#f97316] hover:bg-[#f97316]/90 dark:bg-[#fb923c] dark:text-[#431407] dark:border-[#fb923c] dark:hover:bg-[#fb923c]/90',
}

const acceptClass = computed(() => ACCEPT_SEVERITY_CLASS[options.value?.acceptProps?.severity ?? ''] ?? '')
// Falls back to the theme's own primary colour when no severity is given
// (e.g. no confirm in this app currently does that, but the vocabulary allows it).
const acceptColor = computed(() => (acceptClass.value ? undefined : 'primary'))

// A backdrop click is not an answer (PrimeVue's ConfirmDialog ignored it too);
// Escape and the close button still dismiss. The dialog is described by the
// message in the body — UModal's own `description` would render it a second
// time in the header, so the id is pointed at the body copy instead.
const messageId = useId()
const content = computed(() => ({ ...keepOpenOnOutsideClick, 'aria-describedby': messageId }))

function onOpenChange(open: boolean) {
  if (!open && !confirmStore.busy) dismissConfirm()
}
</script>

<template>
  <UModal
    :open="confirmStore.open"
    :title="options?.header ?? 'Are you sure?'"
    :dismissible="!confirmStore.busy"
    :content="content"
    :ui="{
      // The ink scrim every UModal lies over (main.css `.ledger-scrim`).
      overlay: 'ledger-scrim',
      // Ledger dialogs are square and flat, so no radius or shadow here.
      // `ring-0` cancels the theme's own `ring ring-default`; a real `border`
      // utility gives the edge instead, since Tailwind v4 renders `ring`
      // through `box-shadow` and the two would otherwise race.
      content: 'w-[28rem] max-w-[calc(100%-2rem)] ring-0 border border-surface-200 dark:border-surface-700 divide-y-0',
      // `p-5 sm:p-5` (not `sm:px-5`) pins all four sides at 20px past the `sm`
      // breakpoint too — the theme's own `sm:px-6` only touches the horizontal
      // pair, so an unprefixed override alone loses at `sm` and up.
      header: 'p-5 sm:p-5',
      title: 'text-[20px] font-semibold leading-[30px] text-surface-700 dark:text-surface-200',
      // `static` cancels the theme's own `absolute top-4 end-4`: an absolutely
      // positioned close button takes no space in the header's flex row, so a
      // 40px button there is otherwise invisible to that row's height — the
      // header would size to the title's own line-height plus padding instead
      // of the button's. `ms-auto` replaces the old `end-4` offset by pushing
      // the now-in-flow button to the row's far end.
      close: 'static ms-auto size-10 text-surface-500 dark:text-surface-400 hover:bg-transparent dark:hover:bg-transparent focus-visible:ring-0 focus-visible:outline-none [&_.iconify]:size-4',
      // `pt-0 sm:pt-0`: the theme's `sm:p-6` sets every side, top included, so
      // an unprefixed `pt-0` alone only wins below the `sm` breakpoint.
      body: 'p-5 sm:p-5 pt-0 sm:pt-0 text-[13px] leading-[1.625] text-surface-600 dark:text-surface-300',
      footer: 'p-5 sm:p-5 pt-0 sm:pt-0 justify-end gap-2',
    }"
    @update:open="onOpenChange"
  >
    <template #body>
      <p :id="messageId">{{ options?.message }}</p>
    </template>
    <template #footer>
      <UButton
        :label="options?.rejectLabel ?? 'No'"
        color="neutral"
        variant="link"
        class="h-[34px] border border-transparent px-3 py-1.5 text-[13px] font-semibold text-surface-500 dark:text-surface-400"
        :disabled="confirmStore.busy"
        data-test="confirm-reject"
        @click="rejectConfirm"
      />
      <UButton
        :label="options?.acceptLabel ?? 'Yes'"
        :color="acceptColor"
        :class="['h-[34px] border px-3 py-1.5 text-[13px] font-semibold', acceptClass]"
        :loading="confirmStore.busy"
        data-test="confirm-accept"
        @click="acceptConfirm"
      />
    </template>
  </UModal>
</template>
