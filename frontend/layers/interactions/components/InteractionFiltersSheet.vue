<script setup lang="ts">
/**
 * InteractionFiltersSheet — the interaction feed's filters on a phone.
 *
 * The phone bar holds the module chips and this square button, labelled with
 * how many filters are set. It opens a bottom sheet with the person, the action
 * and the happened-between window: on a desktop the person sits in the bar and
 * the other two in the popover; here the bar has room for the chips only.
 *
 * A DRAFT, unlike the desktop controls, which apply live: picks stay in the
 * sheet until Show actions applies them with one fetch; closing the sheet any
 * other way throws them out. Clear all empties the sheet; the module chips are
 * left alone.
 *
 * "Show actions", with no number: the feed has no count endpoint, and the count
 * only arrives with the page the button asks for.
 */
import { useLocale } from '@nuxt/ui/composables'
import { useInteractionFeedStore } from '../stores/useInteractionFeedStore'

const store = useInteractionFeedStore()
const { humanize } = useAppFormatters()
const { t } = useLocale()

const open = ref(false)

const draft = reactive({
  actorUserId: undefined as string | undefined,
  action: null as string | null,
  from: null as Date | null,
  to: null as Date | null,
})

function seed() {
  draft.actorUserId = store.actorUserId ?? undefined
  draft.action = store.action
  draft.from = store.from
  draft.to = store.to
}

function clear() {
  draft.actorUserId = undefined
  draft.action = null
  draft.from = null
  draft.to = null
}

watch(open, (isOpen) => {
  if (isOpen) seed()
})

async function apply() {
  open.value = false
  store.actorUserId = draft.actorUserId ?? null
  store.action = draft.action
  store.from = draft.from
  store.to = draft.to
  await store.applyFilters()
}

/** What is APPLIED, not the draft: the button speaks for the feed on screen. */
const activeCount = computed(() => {
  let n = 0
  if (store.actorUserId) n++
  if (store.action) n++
  if (store.from || store.to) n++
  return n
})

const actionOptions = computed(() =>
  store.availableActions.map((a) => ({ value: a.action, label: humanize(a.action) })),
)
</script>

<template>
  <USlideover v-model:open="open" side="bottom" title="Filters" :ui="{ content: 'max-h-[90dvh]' }">
    <button
      type="button"
      data-test="interaction-filters-phone-trigger"
      :aria-label="activeCount ? `Filters, ${activeCount} active` : 'Filters'"
      aria-haspopup="dialog"
      class="relative flex size-11 shrink-0 items-center justify-center border"
      :class="activeCount
        ? 'border-surface-900 bg-surface-900 text-surface-0 dark:border-surface-0 dark:bg-surface-0 dark:text-surface-900'
        : 'border-surface-300 bg-surface-0 text-surface-900 dark:border-surface-600 dark:bg-surface-800 dark:text-surface-50'"
      @click="open = true"
    >
      <UIcon name="i-lucide-sliders-horizontal" class="size-5" aria-hidden="true" />
      <span
        v-if="activeCount"
        class="absolute right-1 top-0.5 text-2xs font-semibold tabular-nums"
        aria-hidden="true"
      >{{ activeCount }}</span>
    </button>

    <template #body>
      <div class="flex flex-col gap-5">
        <!-- `label="Person"`: here the user being picked is whoever acted. -->
        <UserPicker v-model:user-id="draft.actorUserId" label="Person" />

        <div class="flex flex-col gap-2">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Action</span>
          <USelectMenu
            v-model="draft.action"
            :items="actionOptions"
            label-key="label"
            value-key="value"
            placeholder="Any action"
            size="xl"
            clear
            class="w-full"
          >
            <template #empty="{ searchTerm }">
              {{ searchTerm ? t('selectMenu.noMatch', { searchTerm }) : store.actionCatalogueLoaded ? 'No actions recorded' : 'Loading…' }}
            </template>
          </USelectMenu>
        </div>

        <!-- Both days INCLUSIVE; the store widens each into the whole local day. -->
        <div data-test="sheet-window" class="flex flex-col gap-2">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Happened between</span>
          <div class="grid grid-cols-2 gap-2">
            <AppDatePicker v-model="draft.from" placeholder="Any start" show-button-bar />
            <AppDatePicker v-model="draft.to" placeholder="Any end" show-button-bar />
          </div>
        </div>
      </div>
    </template>

    <template #footer>
      <div class="flex w-full gap-2">
        <UButton
          data-test="sheet-clear"
          color="neutral"
          variant="outline"
          size="lg"
          label="Clear all"
          class="justify-center"
          @click="clear"
        />
        <UButton data-test="sheet-apply" block size="lg" label="Show actions" class="flex-1" @click="apply" />
      </div>
    </template>
  </USlideover>
</template>
