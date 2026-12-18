<script setup lang="ts">
/**
 * InteractionFilters — the advanced-filter popover for the interaction feed.
 *
 * Holds the axes that refine a set you already have: the occurrence window and
 * the action. The module and the actor stay in the always-visible row, because
 * they are what someone opens the page to ask. `NoteFilters` draws the line in
 * the same place for the same reason.
 *
 * Binds straight to the store's filter refs and live-applies on every change;
 * the store's state is the source of truth, so there is no Apply button.
 *
 * THE ACTION OPTIONS COME FROM THE SERVER. There are twenty-two codes across
 * about forty handlers, and a list held here would have been wrong on the day it
 * was written — the first hand-built attempt at one missed `LinkedToPartner` and
 * `UnlinkedFromPartner`. The labels are derived from the codes with the same
 * `humanize` the entries use, so the server ships codes and this client never
 * holds a table of names.
 *
 * THE OPTIONS NARROW WITH THE MODULE FILTER. Offering `Blocked` to somebody
 * filtering partners promises a result that cannot exist, and the empty page
 * that follows reads as "there is no blocked partner activity" when the truth is
 * "partners cannot be blocked".
 */
import { useLocale } from '@nuxt/ui/composables'
import { useInteractionFeedStore } from '../stores/useInteractionFeedStore'

const store = useInteractionFeedStore()
const { humanize } = useAppFormatters()
// The app-wide select wording (app.vue's locale), so a search miss reads the
// same here as in every other dropdown.
const { t } = useLocale()

const actionOptions = computed(() =>
  store.availableActions.map((a) => ({ value: a.action, label: humanize(a.action) })),
)

function apply() {
  store.applyFilters()
}

function clearAdvanced() {
  store.from = null
  store.to = null
  store.action = null
  store.applyFilters()
}
</script>

<template>
  <UPopover>
    <UButton
      color="neutral"
      variant="outline"
      icon="i-lucide-sliders-horizontal"
    >
      Filters
      <UBadge v-if="store.advancedFilterCount" :label="String(store.advancedFilterCount)" size="sm" color="error" class="size-4 min-w-0 justify-center p-0" />
    </UButton>

    <template #content>
      <div class="flex w-80 flex-col gap-4">
        <div class="flex flex-col gap-1">
          <label class="text-xs font-medium text-surface-600 dark:text-surface-400">Action</label>
          <USelectMenu
            v-model="store.action"
            :items="actionOptions"
            label-key="label"
            value-key="value"
            placeholder="Any action"
            size="sm"
            clear
            @update:model-value="apply"
          >
            <template #empty="{ searchTerm }">
              {{ searchTerm ? t('selectMenu.noMatch', { searchTerm }) : store.actionCatalogueLoaded ? 'No actions recorded' : 'Loading…' }}
            </template>
          </USelectMenu>
        </div>

        <!-- Occurrence window: from / to, each independently optional and
             INCLUSIVE, so the same date in both is a usable one-day query. The
             store widens each picked day into the whole local day before sending
             it — this endpoint binds an instant, not a date. -->
        <div class="flex flex-col gap-3 border border-surface-200 p-3 dark:border-surface-700">
          <p class="flex items-center gap-1.5 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-calendar" class="text-[10px]" />
            Happened between
          </p>

          <div class="flex flex-col gap-1">
            <label class="text-xs font-medium text-surface-600 dark:text-surface-400">From</label>
            <AppDatePicker
              v-model="store.from"
              placeholder="Any date"
              size="sm"
              show-button-bar
              @update:model-value="apply"
            />
          </div>

          <div class="flex flex-col gap-1">
            <label class="text-xs font-medium text-surface-600 dark:text-surface-400">To</label>
            <AppDatePicker
              v-model="store.to"
              placeholder="Any date"
              size="sm"
              show-button-bar
              @update:model-value="apply"
            />
          </div>
        </div>

        <div class="flex justify-end">
          <UButton
            color="neutral"
            variant="ghost"
            label="Clear"
            icon="i-lucide-funnel-x"
            :disabled="!store.advancedFilterCount"
            @click="clearAdvanced"
          />
        </div>
      </div>
    </template>
  </UPopover>
</template>
