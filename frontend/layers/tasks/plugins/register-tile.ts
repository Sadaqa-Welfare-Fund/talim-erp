// Self-registers the Tasks tab. Visible with read OR manage (manage takes
// precedence over read).
//
// Sidebar POSITION is incidental: `ModuleTile` has no ordering field, so order
// is registration order → layer plugin order → the alphabetical scan of
// `layers/*`. `tasks` sorts after `projects`, which is where it is wanted. The
// day a desired order diverges from the alphabet, `ModuleTile` needs an
// `order?: number` — not a workaround here.
import { srmViewPermissions } from '~~/layers/shared/composables/useSrmAccess'

export default defineNuxtPlugin(() => {
  registerModuleTiles({
    key: 'tasks',
    label: 'Tasks',
    icon: 'i-lucide-square-check',
    to: '/tasks',
    anyPermission: srmViewPermissions('tasks'),
  })
})
