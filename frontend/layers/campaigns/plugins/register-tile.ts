// Self-registers the Campaigns tab. Visible with read OR manage (manage takes
// precedence over read).
import { srmViewPermissions } from '~~/layers/shared/composables/useSrmAccess'

export default defineNuxtPlugin(() => {
  registerModuleTiles({
    key: 'campaigns',
    label: 'Campaigns',
    icon: 'i-lucide-megaphone',
    to: '/campaigns',
    anyPermission: srmViewPermissions('campaigns'),
  })
})
