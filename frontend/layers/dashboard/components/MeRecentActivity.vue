<script setup lang="ts">
/**
 * MeRecentActivity — the signed-in user's own last five recorded acts, pulled
 * from the system-wide interaction feed and scoped with `actorUserId`.
 *
 * GATED TWICE, both required. `srm:interactions.read` because the feed is an
 * auditing right implied by nothing else (see `srm-permissions.ts`); a present
 * local user id because an unprovisioned caller has nothing of their own to
 * scope the feed to. Ungated → renders nothing, not even an empty `AppCard` —
 * same convention as `MeAttentionBand`: the parent dashboard decides where the
 * gap goes.
 *
 * The entity dot repeats `MeDueSoonList`'s module-colour convention: the row is
 * scanned by recency, not by module, so colour stays a quiet aside next to the
 * text rather than a chip.
 */
import { INTERACTION_ROUTES } from '~~/layers/interactions/constants/interaction-routes'
import type { InteractionEntityType, InteractionPage } from '~~/layers/interactions/types/interaction'
import { SRM_INTERACTIONS_READ } from '~~/layers/shared/constants/srm-permissions'
import { entityDot, type EntityKind } from '~~/layers/shared/theme/tokens'

const ENTITY_KIND: Record<InteractionEntityType, EntityKind> = {
  Campaigns: 'campaign',
  Partners: 'partner',
  Contacts: 'contact',
  Projects: 'project',
  Tasks: 'task',
  Notes: 'notes',
  Documents: 'documents',
}

const { id, hasPermission } = useMyAccess()
const canSee = computed(() => hasPermission(SRM_INTERACTIONS_READ) && !!id.value)

const rows = ref<InteractionPage['items']>([])
const loaded = ref(false)
/**
 * Set only on a genuine fetch failure. `useApi` already toasts, so this exists
 * purely to keep the empty state honest: without it, a failed request and a
 * caller with no recent activity render as the exact same "No recent
 * activity" card, and only one of those is actually true.
 */
const failed = ref(false)
const { timeAgo } = useAppFormatters()

onMounted(async () => {
  if (!canSee.value) return
  try {
    // 'soft' — a widget on a shared dashboard, not the caller's own page. If
    // `srm:interactions.read` is revoked mid-session, the default 'redirect'
    // policy would send the whole app to /no-access over one optional card;
    // this one should just fail quietly instead. Mirrors `useMeOverviewStore`.
    const page = await useApi().get<InteractionPage>(
      INTERACTION_ROUTES.feed,
      { actorUserId: id.value, pageSize: 5 },
      { forbidden: 'soft' },
    )
    rows.value = page.items
  }
  catch {
    failed.value = true
  }
  finally {
    loaded.value = true
  }
})
</script>

<template>
  <AppCard v-if="canSee" label="Recent activity" icon="i-lucide-history">
    <div v-if="!loaded" class="space-y-2">
      <USkeleton v-for="n in 3" :key="n" class="h-5" />
    </div>
    <AppEmptyState
      v-else-if="failed"
      compact
      icon="i-lucide-triangle-alert"
      title="Couldn't load recent activity"
    />
    <AppEmptyState v-else-if="!rows.length" compact icon="i-lucide-inbox" title="No recent activity" />
    <ul v-else class="divide-y divide-surface-200 dark:divide-surface-800">
      <li v-for="row in rows" :key="row.id" class="flex items-center gap-2 py-2 text-sm">
        <span class="size-2 shrink-0 rounded-full ledger-round" :class="entityDot[ENTITY_KIND[row.entityType]]" />
        <span class="truncate text-surface-700 dark:text-surface-300">
          {{ row.action }} · {{ row.entityName ?? row.entityType }}
        </span>
        <span class="ml-auto shrink-0 text-xs whitespace-nowrap text-surface-400">{{ timeAgo(row.occurredOnUtc) }}</span>
      </li>
    </ul>
  </AppCard>
</template>
