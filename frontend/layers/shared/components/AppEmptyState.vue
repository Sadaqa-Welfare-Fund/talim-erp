<script setup lang="ts">
/**
 * AppEmptyState — "nothing here", printed as a Ledger statement.
 *
 * The call-site API (`icon`, `title`, `subtitle`, `compact`, `#action`) is
 * what every list, panel and table empty row already uses, so it stays; the
 * rendering is LedgerStatement's: left-aligned, one rule mark, no centred icon
 * tile. An empty queue is the most common real state of a young organisation's
 * records, and it gets one line, not a 200px illustration.
 *
 * `icon` is still accepted so no caller breaks, but it is not drawn — the
 * statement's label names the state in words. For a request that FAILED, use
 * AppFailedState instead: "nothing came back" and "there is nothing" are
 * different claims.
 */
import LedgerStatement from './ledger/LedgerStatement.vue'

interface Props {
  /** Accepted for compatibility; the statement draws no icon. */
  icon?: string
  title: string
  subtitle?: string
  /** Tighter padding, for statements inside a table's empty row or a card. */
  compact?: boolean
}

withDefaults(defineProps<Props>(), {
  icon: undefined,
  subtitle: undefined,
  compact: false,
})
</script>

<template>
  <LedgerStatement :label="title" :body="subtitle" :dense="compact">
    <!-- Default-slot content is an action too: callers have passed buttons
         there, and before this they were silently dropped. -->
    <template v-if="$slots.action || $slots.default" #action>
      <slot name="action" />
      <slot />
    </template>
  </LedgerStatement>
</template>
