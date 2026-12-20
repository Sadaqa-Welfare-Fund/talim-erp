// Self-registers the Projects tab. Visible with read OR manage (manage takes
// precedence over read).
import { srmViewPermissions } from '~~/layers/shared/composables/useSrmAccess'

export default defineNuxtPlugin(() => {
  registerModuleTiles({
    key: 'projects',
    label: 'Projects',
    icon: 'i-lucide-folder',
    to: '/projects',
    anyPermission: srmViewPermissions('projects'),
  })
})
