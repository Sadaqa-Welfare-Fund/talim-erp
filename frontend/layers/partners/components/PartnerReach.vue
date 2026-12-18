<script setup lang="ts">
/**
 * PartnerReach — how to reach the partner. Each fact is an act, not just text:
 * it opens what it names (mail client, dialler, browser) and carries a copy
 * button. See `reach-links`. Ported from PartnerDetailHeader.
 */
import type { PartnerDetail } from '~~/layers/partners/types/partner'
import { entityIcon } from '~~/layers/shared/theme/tokens'
import { telHref as toTel, websiteHref as toWebsite } from '~~/layers/shared/utils/reach-links'

const props = defineProps<{ partner: PartnerDetail }>()

const telHref = computed(() => (props.partner.phone ? toTel(props.partner.phone) : undefined))
const websiteHref = computed(() => (props.partner.website ? toWebsite(props.partner.website) : undefined))

// Meta icons carry the module colour, and grey out for a marked state.
const metaIconClass = computed(() =>
  ['Suspended', 'Archived'].includes(props.partner.status.id) ? undefined : entityIcon.partner,
)

const linkCls = 'truncate hover:text-primary-600 hover:underline dark:hover:text-primary-400'
</script>

<template>
  <div>
    <p class="mb-2 text-2xs font-semibold uppercase tracking-wide text-surface-400">Reach</p>
    <div class="flex flex-col gap-1 text-[13px] text-surface-600 dark:text-surface-300">
      <div class="group flex min-w-0 items-center gap-2.5 py-0.5">
        <UIcon name="i-lucide-mail" class="text-2xs" :class="metaIconClass" />
        <a v-if="partner.email" :href="`mailto:${partner.email}`" :class="linkCls">{{ partner.email }}</a>
        <span v-else class="text-surface-400">—</span>
        <AppCopyButton v-if="partner.email" :value="partner.email" label="email" hover-reveal />
      </div>
      <div class="group flex min-w-0 items-center gap-2.5 py-0.5">
        <UIcon name="i-lucide-phone" class="text-2xs" :class="metaIconClass" />
        <a v-if="partner.phone" :href="telHref" :class="[linkCls, 'tabular-nums']">{{ partner.phone }}</a>
        <span v-else class="text-surface-400">—</span>
        <AppCopyButton v-if="partner.phone" :value="partner.phone" label="phone" hover-reveal />
      </div>
      <div class="group flex min-w-0 items-center gap-2.5 py-0.5">
        <UIcon name="i-lucide-globe" class="text-2xs" :class="metaIconClass" />
        <a v-if="partner.website" :href="websiteHref" target="_blank" rel="noopener noreferrer" :class="linkCls">{{ partner.website }}</a>
        <span v-else class="text-surface-400">No website</span>
        <AppCopyButton v-if="partner.website" :value="partner.website" label="website" hover-reveal />
      </div>
    </div>
  </div>
</template>
