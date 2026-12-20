import { useToast } from '@nuxt/ui/composables'

/**
 * Captures Nuxt UI's toast handle while the Nuxt context exists, so
 * `useAppToast()` can fire from anywhere (interceptors, post-await code).
 */
export default defineNuxtPlugin(() => {
  const toast = useToast()
  // `useAppToast`'s `color` is a plain string (it only ever holds one of the
  // four values Nuxt UI's own `Toast['color']` union allows); the cast is
  // narrowing back to that union, not widening away from it.
  setAppToastHandle({ add: t => toast.add(t as Parameters<typeof toast.add>[0]) })
})
