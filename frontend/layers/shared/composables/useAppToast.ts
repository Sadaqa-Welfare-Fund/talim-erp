/**
 * App-wide toast feedback — a thin, consistent wrapper over Nuxt UI's toaster.
 * Every feature notifies through the semantic methods here
 * (`success`/`error`/`info`/`warn`) so severity, duration, and wording stay
 * uniform, with one place to tune them.
 *
 * Why a registered handle rather than calling `useToast()` here: Nuxt UI's
 * `useToast()` reads Nuxt state, which needs the Nuxt context — it fails
 * post-`await` in a component and from a `$fetch` interceptor, exactly where
 * failure toasts are raised. `plugins/app-toast.client.ts` captures the handle
 * once, inside the context, and everything else fires through it from anywhere.
 * Rendering: `<UApp :toaster>` in app.vue.
 *
 * Wording convention: sentence case, active voice — `summary` is the outcome
 * ("Partner created", "Couldn't save partner"), `detail` the specifics.
 */

type Severity = 'success' | 'info' | 'warn' | 'error'

export interface AppToastHandle {
  add: (toast: { title: string, description?: string, color: string, duration: number, icon: string }) => unknown
}

// Errors linger longest (more read time); successes are a quick confirm.
const DEFAULT_LIFE: Record<Severity, number> = {
  success: 3000,
  info: 4000,
  warn: 5000,
  error: 6000,
}

const COLOR: Record<Severity, string> = {
  success: 'success',
  info: 'info',
  warn: 'warning',
  error: 'error',
}

// Aura showed a severity glyph on every toast; Nuxt UI only renders one when
// the payload carries `icon`, so this is what keeps that affordance.
const ICON: Record<Severity, string> = {
  success: 'i-lucide-check',
  info: 'i-lucide-info',
  warn: 'i-lucide-triangle-alert',
  error: 'i-lucide-circle-x',
}

let handle: AppToastHandle | null = null

/** Called by the client plugin; tests call it to observe toasts. */
export function setAppToastHandle(next: AppToastHandle | null): void {
  handle = next
}

export function useAppToast() {
  function show(severity: Severity, summary: string, detail?: string, life?: number): void {
    // Server has no toaster; nothing to render.
    if (!handle) return
    try {
      handle.add({
        title: summary,
        description: detail,
        color: COLOR[severity],
        duration: life ?? DEFAULT_LIFE[severity],
        icon: ICON[severity],
      })
    }
    catch (err) {
      console.warn('[useAppToast] could not show toast:', summary, detail ?? '', err)
    }
  }

  return {
    success: (summary: string, detail?: string, life?: number) => show('success', summary, detail, life),
    info: (summary: string, detail?: string, life?: number) => show('info', summary, detail, life),
    warn: (summary: string, detail?: string, life?: number) => show('warn', summary, detail, life),
    error: (summary: string, detail?: string, life?: number) => show('error', summary, detail, life),
  }
}
