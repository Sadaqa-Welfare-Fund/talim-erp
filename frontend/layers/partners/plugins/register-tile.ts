// Self-registers the Partners tab. Visible with read OR manage (manage takes
// precedence over read).
import { srmViewPermissions } from '~~/layers/shared/composables/useSrmAccess'

export default defineNuxtPlugin(() => {
  registerModuleTiles({
    key: 'partners',
    label: 'Partners',
    icon: 'i-lucide-building-2',
    to: '/partners',
    anyPermission: srmViewPermissions('partners'),
  })
})
