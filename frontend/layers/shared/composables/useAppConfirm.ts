import { reactive } from 'vue'

/**
 * The app's confirmation dialog — replaces PrimeVue's `useConfirm()`.
 *
 * Nuxt UI has no drop-in, so this is a small store plus the `<AppConfirmDialog>`
 * host mounted once in app.vue. The `require()` payload keeps PrimeVue's
 * vocabulary so converting a call site is renaming `useConfirm()` to
 * `useAppConfirm()`. Adapted from sadaqa's useAppConfirm, plus `onHide`, which
 * PartnerForm's leave guard relies on.
 */

export interface AppConfirmButtonProps {
  /** PrimeVue severity vocabulary: 'danger' | 'warn' | 'secondary' | … */
  severity?: string
  text?: boolean
  /** PrimeVue sizing vocabulary carried over from call sites; the dialog's buttons are one fixed size (see visual targets), so this is accepted but unused. */
  size?: string
}

export interface AppConfirmOptions {
  header?: string
  message?: string
  /** Accepted for call-site compatibility; the dialog does not render it (it never did). */
  icon?: string
  acceptLabel?: string
  rejectLabel?: string
  acceptProps?: AppConfirmButtonProps
  rejectProps?: AppConfirmButtonProps
  accept?: () => void | Promise<void>
  reject?: () => void
  /** Fires on every close — after accept, after reject, and alone on dismissal. */
  onHide?: () => void
}

export const confirmStore = reactive<{
  open: boolean
  options: AppConfirmOptions | null
  busy: boolean
}>({
  open: false,
  options: null,
  busy: false,
})

export function requireConfirm(options: AppConfirmOptions): void {
  confirmStore.options = options
  confirmStore.busy = false
  confirmStore.open = true
}

/** Closes the dialog. On its own this is a dismissal (Escape, overlay, close button). */
export function dismissConfirm(): void {
  const options = confirmStore.options
  confirmStore.open = false
  confirmStore.options = null
  confirmStore.busy = false
  options?.onHide?.()
}

export async function acceptConfirm(): Promise<void> {
  const options = confirmStore.options
  if (!options || confirmStore.busy) return
  confirmStore.busy = true
  try {
    await options.accept?.()
  }
  finally {
    dismissConfirm()
  }
}

export function rejectConfirm(): void {
  const options = confirmStore.options
  if (!options || confirmStore.busy) return
  options.reject?.()
  dismissConfirm()
}

export function useAppConfirm() {
  return { require: requireConfirm }
}
