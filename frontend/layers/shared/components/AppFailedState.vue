<script setup lang="ts">
/**
 * AppFailedState — "the read did not come back", printed as an alert
 * statement with a retry.
 *
 * The counterpart to AppEmptyState, and deliberately a different shape: a
 * failed list rendered as "No partners yet" makes a claim about the
 * organisation that nobody established, and may invite someone to create a
 * record that already exists. `useApi` has toasted the server's reason, but a
 * toast is gone in seconds and this statement is what the reader is still
 * looking at — so it names the failure and offers the retry in place.
 *
 * The retry only emits: the caller owns the fetch (a store action or a page's
 * own loader) and binds it with `@retry`. Pass `#action` to replace the button.
 */
import LedgerStatement from './ledger/LedgerStatement.vue'

interface Props {
  title: string
  /** One short sentence; the server's reason already went out as a toast. */
  subtitle?: string
  /** Tighter padding, for a table's empty row or a panel. */
  compact?: boolean
  /** Spins the retry button while the refetch is in flight. */
  retrying?: boolean
}

withDefaults(defineProps<Props>(), {
  subtitle: 'The request did not complete, so this list is not known to be empty. Try again.',
  compact: false,
  retrying: false,
})

const emit = defineEmits<{ retry: [] }>()
</script>

<template>
  <LedgerStatement tone="alert" :label="title" :body="subtitle" :dense="compact">
    <template #action>
      <slot name="action">
        <UButton
          color="neutral"
          variant="outline"
          size="sm"
          label="Try again"
          icon="i-lucide-refresh-cw"
          :loading="retrying"
          @click="emit('retry')"
        />
      </slot>
    </template>
  </LedgerStatement>
</template>
