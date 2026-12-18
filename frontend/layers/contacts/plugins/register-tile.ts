// Self-registers the Contacts tab. Visible with read OR manage (manage takes
// precedence over read).
import { srmViewPermissions } from '~~/layers/shared/composables/useSrmAccess'

export default defineNuxtPlugin(() => {
  registerModuleTiles({
    key: 'contacts',
    label: 'Contacts',
    icon: 'i-lucide-id-card',
    to: '/contacts',
    anyPermission: srmViewPermissions('contacts'),
  })
})
