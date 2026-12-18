/**
 * usePartnerFootprint — what the Overview counts about a partner, and its most
 * recent projects.
 *
 * NO COUNTS ON THE PARTNER READ MODEL, so each figure is the `totalCount` of an
 * existing paged list asked for one row. The filters are the lists' own:
 *   Projects delivered  projects  `partnerIds=<id>&status=Completed`
 *   Contacts            contacts  `partnerId=<id>&isActive=true`
 *   Open tasks          tasks     `partnerIds=<id>&liveOnly=true`
 *   Recent projects     projects  `partnerIds=<id>`, three rows; its total also
 *                       feeds the Projects tab badge, so it is asked once.
 *
 * The list stores are not reused: they are page-size-5 singletons the tab panels
 * drive, and borrowing them would repaint a panel's roster with a one-row page.
 *
 * GATED PER MODULE. A figure the caller may not read is `null` — not requested,
 * so never a 403. A failed figure is `failed`, and loading is `loading`: neither
 * is ever reported as a 0. Each request is `forbidden: 'soft', toast: false`, so
 * a grant revoked mid-session leaves the page in place without a toast; a
 * 4xx/5xx still toasts through `useApi`, which offers no way to silence it.
 *
 * Fetched on mount (never during SSR) and again whenever the partner or the
 * gates change; answers for a partner already left are dropped.
 */
import type { MaybeRefOrGetter } from 'vue'
import type { Project } from '~~/layers/projects/types/project'
import { PROJECT_ROUTES } from '~~/layers/projects/constants/project-routes'
import { CONTACT_ROUTES } from '~~/layers/contacts/constants/contact-routes'
import { TASK_ROUTES } from '~~/layers/tasks/constants/task-routes'

export interface FootprintGates { projects: boolean, contacts: boolean, tasks: boolean }

export type FootprintCount =
  | { status: 'loading' }
  | { status: 'ready', count: number }
  | { status: 'failed' }

export type RecentProjects =
  | { status: 'loading' }
  | { status: 'ready', items: Project[], total: number }
  | { status: 'failed' }

/** `null` on any field: the caller may not read that module. */
export interface PartnerFootprint {
  delivered: FootprintCount | null
  contacts: FootprintCount | null
  openTasks: FootprintCount | null
  recent: RecentProjects | null
}

export const RECENT_PROJECTS = 3

interface Page<T> { items: T[], totalCount: number }

const QUIET = { forbidden: 'soft', toast: false } as const

export function usePartnerFootprint(
  partnerId: MaybeRefOrGetter<string>,
  gates: MaybeRefOrGetter<FootprintGates>,
) {
  // Seeded from the gates, so the first render already shows skeletons where
  // figures will land rather than nothing until mount.
  const seed = (allowed: boolean) => (allowed ? { status: 'loading' as const } : null)
  const initial = toValue(gates)
  const footprint = reactive<PartnerFootprint>({
    delivered: seed(initial.projects),
    contacts: seed(initial.contacts),
    openTasks: seed(initial.tasks),
    recent: seed(initial.projects),
  })

  let token = 0

  function load() {
    const id = toValue(partnerId)
    const can = toValue(gates)
    const mine = ++token
    const api = useApi()

    const count = (key: 'delivered' | 'contacts' | 'openTasks', allowed: boolean, url: string, filters: Record<string, unknown>) => {
      if (!allowed) {
        footprint[key] = null
        return
      }
      footprint[key] = { status: 'loading' }
      api.get<Page<unknown>>(url, { ...filters, pageNumber: 1, pageSize: 1 }, QUIET)
        .then((p) => { if (mine === token) footprint[key] = { status: 'ready', count: p.totalCount } })
        .catch(() => { if (mine === token) footprint[key] = { status: 'failed' } })
    }

    count('delivered', can.projects, PROJECT_ROUTES.list, { partnerIds: [id], status: 'Completed' })
    count('contacts', can.contacts, CONTACT_ROUTES.list, { partnerId: id, isActive: true })
    count('openTasks', can.tasks, TASK_ROUTES.list, { partnerIds: [id], liveOnly: true })

    if (!can.projects) {
      footprint.recent = null
      return
    }
    footprint.recent = { status: 'loading' }
    api.get<Page<Project>>(PROJECT_ROUTES.list, { partnerIds: [id], pageNumber: 1, pageSize: RECENT_PROJECTS }, QUIET)
      .then((p) => { if (mine === token) footprint.recent = { status: 'ready', items: p.items, total: p.totalCount } })
      .catch(() => { if (mine === token) footprint.recent = { status: 'failed' } })
  }

  onMounted(load)
  watch(
    () => {
      const g = toValue(gates)
      return [toValue(partnerId), g.projects, g.contacts, g.tasks].join('|')
    },
    load,
  )

  return footprint
}
