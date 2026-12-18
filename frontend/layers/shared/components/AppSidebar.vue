<script setup lang="ts">
import { DEFAULT_SECTION, type ModuleTile } from '~~/layers/dashboard/composables/useModules'

defineProps<{ open?: boolean }>()
const emit = defineEmits<{ close: [] }>()

const { tiles } = useModules()
const route = useRoute()

/**
 * The sections, IN RENDER ORDER. Leading ones follow the Dashboard link; the
 * trailing ones are pinned to the base of the nav by `mt-auto`.
 *
 * ORDER IS DECLARED HERE, and that is the whole reason these arrays exist. The
 * previous shape built the groups by iterating `tiles`, so order was
 * registration order → layer plugin order → the alphabetical scan of `layers/*`.
 * That works only while the alphabet happens to agree with the layout. It does
 * not for `Records`: `notes` sorts between `identity` and `partners`, so a
 * tile-built grouping registers System first and renders Records BENEATH it —
 * two sections in the footer, in the wrong order, for no reason a reader could
 * see.
 *
 * Named strings rather than a section registry with `placement`/`onHub` fields:
 * there are three sections, two lead and one sinks, and the dashboard hub
 * already decides its own membership. Two arrays say it in one glance.
 *
 * The cost, accepted: a tile declaring a section named by NEITHER array renders
 * nowhere rather than erroring. Both arrays sit here together, and a vanished
 * tile is noticed the moment anyone opens the sidebar.
 */
const TOP_SECTIONS: readonly string[] = [DEFAULT_SECTION, 'Records']
const BOTTOM_SECTIONS: readonly string[] = ['System']

/**
 * Tiles grouped under the named sections, in the order named.
 *
 * A section with nothing visible in it is DROPPED, heading and all. Not tidiness
 * — `Records` holds one tile, gated on note access, so a caller without it
 * empties the section completely; the heading would survive alone and announce a
 * resource they cannot reach, which is the opposite of what this app does
 * everywhere else. The old map-built grouping had this property for free (a
 * section with no tiles never entered the map), so the filter restores it rather
 * than adding it.
 *
 * `Operations` is EXEMPT, and the exemption is load-bearing rather than a
 * special case for its own sake: Dashboard renders inside that section and is
 * not a tile, so `items` can be empty while the section still has something to
 * show. A caller holding no module permission at all would otherwise lose the
 * Dashboard link, which is ungated and has always rendered.
 */
function group(names: readonly string[]): { name: string, items: ModuleTile[] }[] {
  return names
    .map((name) => ({
      name,
      items: tiles.value
        .filter((t) => (t.section ?? DEFAULT_SECTION) === name)
        // `order` first where a tile declares one; everything else keeps
        // registration order behind it. `sort` is stable, so tiles without an
        // order — the whole of Operations — stay in the alphabetical layer-scan
        // order they arrived in.
        .sort((a, b) => (a.order ?? Infinity) - (b.order ?? Infinity)),
    }))
    .filter((s) => s.items.length > 0 || s.name === DEFAULT_SECTION)
}

const topSections = computed(() => group(TOP_SECTIONS))
const bottomSections = computed(() => group(BOTTOM_SECTIONS))

// Desktop-only collapse (icon-only rail). Persisted; defaults expanded.
// Mobile offcanvas is unaffected — all collapse styling is `lg:`-gated.
// `initOnMounted` defers the storage read to onMounted so it doesn't race
// hydration — without it the pre-mount read + synthetic storage-event round
// trip swallows the very first toggle click.
const collapsed = useLocalStorage('sidebar-collapsed', false, { initOnMounted: true })

function isActive(to: string): boolean {
  return to === '/' ? route.path === '/' : route.path.startsWith(to)
}
</script>

<template>
  <!-- Scrim (mobile only) -->
  <div v-if="open" class="fixed inset-0 z-30 bg-surface-900/50 lg:hidden" @click="emit('close')" />

  <aside
    class="app-rail fixed inset-y-0 left-0 z-40 flex w-64 flex-col border-r border-surface-200 bg-surface-0 text-surface-600 transition-all duration-200 lg:static lg:translate-x-0 dark:border-surface-700 dark:bg-surface-800 dark:text-surface-300"
    :class="[
      open ? 'translate-x-0' : '-translate-x-full',
      collapsed ? 'lg:w-20' : 'lg:w-64',
    ]"
  >
    <!-- Brand + collapse toggle -->
    <div
      class="flex h-16 flex-none items-center gap-3 border-b border-surface-200 px-5 dark:border-surface-700"
      :class="collapsed ? 'lg:justify-center lg:gap-1 lg:px-0' : ''"
    >
      <img
        src="/app_logo.svg"
        alt="Talim ERP"
        class="h-7 w-7 flex-none object-contain"
      >
      <span class="flex min-w-0 flex-col leading-tight" :class="collapsed ? 'lg:hidden' : ''">
        <span class="text-[15px] font-semibold tracking-tight text-surface-900 dark:text-surface-100"
          >Talim ERP</span
        >
        <span class="text-2xs uppercase tracking-wider text-surface-400">Relationship Mgmt</span>
      </span>

      <button
        type="button"
        class="hidden h-6 w-6 flex-none items-center justify-center text-surface-400 transition hover:bg-surface-100 hover:text-surface-700 lg:flex dark:hover:bg-surface-700 dark:hover:text-surface-200"
        :class="collapsed ? '' : 'lg:ml-auto'"
        :aria-label="collapsed ? 'Expand sidebar' : 'Collapse sidebar'"
        @click="collapsed = !collapsed"
      >
        <UIcon :name="collapsed ? 'i-lucide-chevron-right' : 'i-lucide-chevron-left'" class="text-xs" />
      </button>
    </div>

    <!-- Navigation -->
    <nav class="app-scroll flex flex-1 flex-col overflow-y-auto px-3 py-4">
      <!-- Leading sections: Operations, then Records. -->
      <template v-for="section in topSections" :key="section.name">
        <p
          class="px-3 pb-1.5 pt-2 text-[10.5px] font-extralight uppercase tracking-wider text-surface-400"
          :class="collapsed ? 'lg:hidden' : ''"
        >
          {{ section.name }}
        </p>

        <!-- Dashboard is NOT a tile, and is written out rather than registered.
             Its route is `/`, and `isActive` matches it by EXACT path while
             every tile matches by PREFIX — as a tile it would read as active on
             every route in the app. It also carries no permission and already
             appears on the hub as a card, so a tile would need excluding from
             the page it links to. One row does not earn a match-rule field on
             `ModuleTile`.

             It renders inside Operations rather than above the loop, so the
             heading is emitted once by the loop and not a second time here. -->
        <NuxtLink
          v-if="section.name === DEFAULT_SECTION"
          to="/"
          class="nav-item group relative mb-0.5 flex items-center gap-3 px-3 py-2.5 text-sm font-medium transition"
          :class="[
            isActive('/')
              ? 'bg-primary-50 text-primary-600 dark:bg-primary-950/40 dark:text-primary-400'
              : 'text-surface-600 hover:bg-surface-100 hover:text-surface-900 dark:text-surface-300 dark:hover:bg-surface-700 dark:hover:text-white',
            collapsed ? 'lg:justify-center lg:px-0' : '',
          ]"
          :title="collapsed ? 'Dashboard' : undefined"
          @click="emit('close')"
        >
          <UIcon name="i-lucide-layout-grid" class="text-[15px]" />
          <span :class="collapsed ? 'lg:hidden' : ''">Dashboard</span>
        </NuxtLink>

        <NuxtLink
          v-for="tile in section.items"
          :key="tile.key"
          :to="tile.to"
          class="nav-item group relative mb-0.5 flex items-center gap-3 px-3 py-2.5 text-sm font-medium transition"
          :class="[
            isActive(tile.to)
              ? 'bg-primary-50 text-primary-600 dark:bg-primary-950/40 dark:text-primary-400'
              : 'text-surface-600 hover:bg-surface-100 hover:text-surface-900 dark:text-surface-300 dark:hover:bg-surface-700 dark:hover:text-white',
            collapsed ? 'lg:justify-center lg:px-0' : '',
          ]"
          :title="collapsed ? tile.label : undefined"
          @click="emit('close')"
        >
          <UIcon :name="tile.icon" class="text-[15px]" />
          <span :class="collapsed ? 'lg:hidden' : ''">{{ tile.label }}</span>
        </NuxtLink>
      </template>

      <!-- Bottom groups (System). `mt-auto` sinks the whole cluster to the base
           of the nav, above the account footer. -->
      <div v-if="bottomSections.length" class="mt-auto pt-4">
        <template v-for="section in bottomSections" :key="section.name">
          <p
            class="px-3 pb-1.5 pt-2 text-[10.5px] font-extralight uppercase tracking-wider text-surface-400"
            :class="collapsed ? 'lg:hidden' : ''"
          >
            {{ section.name }}
          </p>
          <NuxtLink
            v-for="tile in section.items"
            :key="tile.key"
            :to="tile.to"
            class="nav-item group relative mb-0.5 flex items-center gap-3 px-3 py-2.5 text-sm font-medium transition"
            :class="[
              isActive(tile.to)
                ? 'bg-primary-50 text-primary-600 dark:bg-primary-950/40 dark:text-primary-400'
                : 'text-surface-600 hover:bg-surface-100 hover:text-surface-900 dark:text-surface-300 dark:hover:bg-surface-700 dark:hover:text-white',
              collapsed ? 'lg:justify-center lg:px-0' : '',
            ]"
            :title="collapsed ? tile.label : undefined"
            @click="emit('close')"
          >
            <UIcon :name="tile.icon" class="text-[15px]" />
            <span :class="collapsed ? 'lg:hidden' : ''">{{ tile.label }}</span>
          </NuxtLink>
        </template>
      </div>
    </nav>

    <!-- Account -->
    <div class="flex-none border-t border-surface-200 p-3 dark:border-surface-700">
      <UserMenu :collapsed="collapsed" />
    </div>
  </aside>
</template>
