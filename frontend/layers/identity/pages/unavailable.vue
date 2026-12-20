<script setup lang="ts">
/**
 * The access read could not be made.
 *
 * NOT A DEAD END, and that is the whole design. The failure is almost always
 * transient, so the action here is to try again — a screen whose only exit is
 * signing out costs the caller their session over a fault that is usually gone
 * in seconds, and makes recovery slower than doing nothing at all.
 *
 * NOT REACHED BY AN UNAUTHENTICATED CALLER either. `auth.global` sends a 401
 * that survived its refresh to the login path instead, because retrying is the
 * one thing that cannot help there.
 *
 * WHY THE CALLER IS HERE RATHER THAN IN THE APP: without the access read there
 * are no permissions, so every control is hidden and every request answers an
 * error. Admitting them would produce an empty shell covered in red toasts,
 * explaining nothing. This says the same thing honestly and offers the only
 * useful move.
 *
 * `next` carries where they were going. Resuming it is the second half of a
 * retry: they were on their way somewhere when this happened, and landing on
 * the dashboard afterwards loses the intent that started it.
 */
definePageMeta({ title: 'Unavailable', layout: 'auth' })

const route = useRoute()
const access = useMyAccess()
const { logout } = useAuth()

const retrying = ref(false)
const failedAgain = ref(false)

/**
 * The same guard `handleAuthFailure` applies to its own redirect: internal,
 * not protocol-relative, not back into the auth flow.
 */
const next = computed(() => {
  const raw = route.query.next
  const path = typeof raw === 'string' ? raw : ''
  return path.startsWith('/') && !path.startsWith('//') && !path.startsWith('/auth/')
    ? path
    : '/'
})

async function retry() {
  if (retrying.value) return
  retrying.value = true
  failedAgain.value = false
  try {
    // `fetch` caches only on success, so this genuinely re-attempts rather than
    // returning the failure it already has.
    await access.fetch()
    await navigateTo(next.value)
  }
  catch {
    // Still down. Keep the caller here, signed in, and let them decide when to
    // try again — a page that signs them out on a second failure punishes them
    // for the backend's outage.
    failedAgain.value = true
  }
  finally {
    retrying.value = false
  }
}
</script>

<template>
  <div
    class="w-full max-w-md border border-surface-200 bg-surface-0 p-8 text-center dark:border-surface-800 dark:bg-surface-800"
  >
    <span
      class="mx-auto mb-5 grid h-14 w-14 place-items-center bg-surface-100 text-surface-500 dark:bg-surface-800 dark:text-surface-400"
    >
      <!-- A server glyph, not a cloud-off one: the icon set this page first
           used had no cloud-off. A missing glyph renders NOTHING, so the tinted
           square came up empty and read as a theme fault rather than a typo. -->
      <UIcon name="i-lucide-server" class="text-2xl" />
    </span>
    <h1 class="mb-2 text-xl font-bold text-surface-900 dark:text-surface-50">
      Talim ERP is not reachable
    </h1>
    <!-- The cause is named as the system, not the caller. They did nothing
         wrong and there is nothing about their account to fix. -->
    <p class="mb-6 text-sm leading-relaxed text-surface-500 dark:text-surface-400">
      We could not check what you have access to, so we have not let you in on a
      guess. This is usually brief. Try again in a moment.
    </p>

    <p v-if="failedAgain" class="mb-4 text-[13px] font-medium text-amber-600 dark:text-amber-400">
      Still not reachable. Your session is intact — try again shortly.
    </p>

    <div class="flex flex-col gap-2">
      <!-- One attempt per press. No polling: the caller decides when, and a
           backend already struggling does not need a timer from every open
           tab. -->
      <UButton
        label="Try Again"
        icon="i-lucide-refresh-cw"
        :loading="retrying"
        class="w-full justify-center"
        @click="retry"
      />
      <UButton
        color="neutral"
        variant="ghost"
        label="Sign Out"
        icon="i-lucide-log-out"
        class="w-full justify-center"
        @click="logout"
      />
    </div>
  </div>
</template>
