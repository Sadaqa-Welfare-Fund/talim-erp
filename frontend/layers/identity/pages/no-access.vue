<script setup lang="ts">
/**
 * Three situations, one gate, one page.
 *
 * All three mean "no permissions, do not enter", and none of them changes what
 * the caller may do. Only the sentence differs, and it differs because the
 * three send a person to THREE DIFFERENT PEOPLE for a fix: one needs an account
 * created, one needs it reinstated, one needs modules granted. A single message
 * covering all of them sends everybody to argue with whoever they find first.
 *
 * ONE PAGE, NOT THREE ROUTES. They share a layout, a sign-out action and a
 * gate, and differ by a paragraph. Three routes would be three files that have
 * to be kept looking alike.
 *
 * Read off the response the client already holds. No extra call, no new state.
 *
 * `id === null` IS CHECKED FIRST, and the order is load-bearing. A caller with
 * no mirrored row has no `isActive` to speak of — the endpoint defaults it to
 * `true` rather than recording it — so reading the flag first would describe
 * somebody who has no state to describe, and would do it wrong.
 */
definePageMeta({ title: 'No access', layout: 'auth' })

const { logout } = useAuth()
const { id, isActive } = useMyAccess()

type Situation = 'unprovisioned' | 'revoked' | 'ungranted'

const situation = computed<Situation>(() => {
  if (id.value === null) return 'unprovisioned'
  if (!isActive.value) return 'revoked'
  return 'ungranted'
})

const COPY: Record<Situation, { icon: string, title: string, body: string }> = {
  unprovisioned: {
    icon: 'i-lucide-user-plus',
    title: 'No account here yet',
    body: 'You are signed in, but there is no Talim ERP account for you yet. Ask whoever provisions accounts to create one, then sign in again.',
  },
  revoked: {
    icon: 'i-lucide-ban',
    title: 'Access revoked',
    body: 'Your Talim ERP account is no longer active. If you believe this is a mistake, ask whoever administers access to reinstate it.',
  },
  ungranted: {
    icon: 'i-lucide-lock',
    title: 'No modules granted',
    body: 'Your account exists but has not been granted any modules. Ask a Talim ERP administrator for the access you need, then sign in again.',
  },
}

const copy = computed(() => COPY[situation.value])
</script>

<template>
  <div
    class="w-full max-w-md border border-surface-200 bg-surface-0 p-8 text-center dark:border-surface-800 dark:bg-surface-800"
  >
    <span
      class="mx-auto mb-5 grid h-14 w-14 place-items-center bg-surface-100 text-surface-500 dark:bg-surface-800 dark:text-surface-400"
    >
      <UIcon :name="copy.icon" class="text-2xl" />
    </span>
    <h1 class="mb-2 text-xl font-bold text-surface-900 dark:text-surface-50">{{ copy.title }}</h1>
    <p class="mb-6 text-sm leading-relaxed text-surface-500 dark:text-surface-400">
      {{ copy.body }}
    </p>
    <!-- The only action any of the three has. Nothing here is retryable: the
         answer came back, it just was not access. -->
    <UButton
      color="neutral"
      variant="outline"
      label="Sign Out"
      icon="i-lucide-log-out"
      class="w-full justify-center"
      @click="logout"
    />
  </div>
</template>
