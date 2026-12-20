/**
 * `content` for a UModal that closes on Escape and its close button but not on
 * a click outside it — the behaviour every dialog in this app had under
 * PrimeVue, whose Dialog ignored the mask unless told otherwise.
 *
 * UModal's own `dismissible="false"` would also swallow Escape, so this stops
 * only the outside interaction: reka dismisses a layer after its
 * `interactOutside` handlers run, unless one of them prevented the event. A
 * stray click on the backdrop therefore keeps a half-filled form open.
 */
export const keepOpenOnOutsideClick = {
  onInteractOutside: (event: Event) => event.preventDefault(),
}
