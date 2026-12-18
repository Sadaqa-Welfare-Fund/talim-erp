<script setup lang="ts">
/**
 * /system-settings — the section's own landing route. It renders nothing; the
 * middleware sends the caller to the first tab they can actually see.
 *
 * THE ROUTE EXISTS BECAUSE THE NAV TILE POINTS AT IT. `register-tile.ts` offers
 * "System Settings" at this address to anyone holding either authz or catalogue
 * access, and a tile whose destination has no route answers 404.
 *
 * IT WAS LOST TO A RENAME, not a deletion. This path used to BE the roles page;
 * splitting the section moved that file to `roles/index.vue` and left nothing
 * behind, so the address the tile had always used stopped resolving. The
 * redirect that belongs here was already written, tested and documented one
 * commit earlier — `systemSettingsLanding` had no caller in the whole
 * application until this file, which is the shape a regression like this takes:
 * not a broken function, an unreferenced one.
 *
 * THE DESTINATION IS COMPUTED, NEVER FIXED. Landing everyone on Roles would
 * send a catalogues-only caller to a tab that is not rendered for them; the
 * middleware picks the first tab their permissions actually admit, and evicts a
 * caller holding neither. See `useSystemSettingsTabs` for why that lives in
 * middleware rather than in this setup.
 *
 * Sibling of `catalogues/index.vue`, which does the same job one level down.
 */
import { systemSettingsLanding } from '~~/layers/identity/composables/useSystemSettingsTabs'

definePageMeta({
  layout: 'dashboard',
  middleware: systemSettingsLanding(),
})
</script>

<template>
  <div />
</template>
