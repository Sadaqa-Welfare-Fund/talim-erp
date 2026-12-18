<script setup lang="ts">
/**
 * /system-settings/catalogues — the Catalogues tab's own landing route. It
 * renders nothing; the middleware sends the caller to the first curated
 * catalogue.
 *
 * An empty right pane beside a full rail would be a screen asking a question it
 * could answer itself: there is nothing to choose BETWEEN yet, only somewhere to
 * start.
 *
 * THE ROUTE EXISTS SO THE TAB HAS A STABLE ADDRESS. The strip links here rather
 * than at whichever catalogue happens to sort first, so reordering the registry
 * never rewrites the tab.
 *
 * MIDDLEWARE, IN ORDER: the tab guard answers first — a caller without catalogue
 * access is sent to their own tab before the redirect is considered. The
 * redirect is here rather than in setup for the reason given in
 * `systemSettingsLanding`: from setup it lands empty until a reload.
 */
import { CURATED_CATALOGUES } from '~~/layers/catalogues/constants/catalogue-registry'
import { systemSettingsTabGuard } from '~~/layers/identity/composables/useSystemSettingsTabs'

definePageMeta({
  layout: 'dashboard',
  middleware: [
    systemSettingsTabGuard('catalogues'),
    () => navigateTo(`/system-settings/catalogues/${CURATED_CATALOGUES[0]!.key}`, { replace: true }),
  ],
})
</script>

<template>
  <div />
</template>
