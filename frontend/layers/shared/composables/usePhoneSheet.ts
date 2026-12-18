/**
 * usePhoneSheet — how a create/edit modal lays out on a phone.
 *
 * Below md the modal takes the whole screen and its confirm is pinned to the
 * bottom, across the width, where a thumb reaches it however long the form
 * grows. The header's close button dismisses, so the bar carries the one
 * action alone — callers drop Cancel when `phone` is true. The footer pads for
 * the iPhone home indicator.
 *
 * Wider screens get nothing: the centred dialog stays as it was.
 *
 *   const { phone, sheet, confirm } = usePhoneSheet()
 *   <UModal v-bind="sheet" …>
 *     <template #footer>
 *       <UButton v-if="!phone" label="Cancel" … />
 *       <UButton v-bind="confirm" label="Save" … />
 */
export function usePhoneSheet() {
  // Same breakpoint as the partner tabs' phone layouts.
  const phone = useMediaQuery('(max-width: 767.98px)')

  const sheet = computed(() => ({
    fullscreen: phone.value,
    ui: phone.value ? { footer: 'pb-[max(1rem,env(safe-area-inset-bottom))]' } : undefined,
  }))

  const confirm = computed(() => (phone.value ? { block: true, size: 'lg' as const } : {}))

  return { phone, sheet, confirm }
}
