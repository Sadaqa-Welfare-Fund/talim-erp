import type { ProblemDetails } from '~/types'

/** What an admin can do to a team member's account from the member page. */
export type LifecycleAction = 'deactivate' | 'reactivate' | 'delete'

export interface LifecycleState {
  /** The actions to render, in order. Empty hides the group. */
  visible: LifecycleAction[]
  /** When set, every visible action renders disabled with this reason. */
  disabledReason: string | null
}

/** Same words as the server's 409, so the UI and the backstop agree. */
export const SELF_LIFECYCLE_REASON = "You can't deactivate or delete yourself."
export const INACTIVE_ROLES_REASON = 'Reactivate to assign roles.'

/**
 * Which lifecycle actions the member page offers.
 *
 * Self is SHOWN DISABLED, not hidden: an admin on their own page should learn why it offers nothing. The server
 * refuses with 409 anyway, so this is a courtesy, not the guard.
 */
export function lifecycleState(i: { canManage: boolean, isSelf: boolean, isActive: boolean }): LifecycleState {
  if (!i.canManage) return { visible: [], disabledReason: null }
  return {
    visible: i.isActive ? ['deactivate', 'delete'] : ['reactivate', 'delete'],
    disabledReason: i.isSelf ? SELF_LIFECYCLE_REASON : null,
  }
}

/**
 * The toast for a failed lifecycle call. The server's `detail` names the guard that refused (last access manager,
 * seed admin, ...), so it is the description whenever there is one.
 */
export function lifecycleErrorToast(
  action: LifecycleAction,
  name: string,
  err: unknown,
): { summary: string, detail: string } {
  const serverDetail = (err as { data?: ProblemDetails } | null)?.data?.detail
  return {
    summary: `Couldn't ${action} ${name}`,
    detail: typeof serverDetail === 'string' && serverDetail.length > 0
      ? serverDetail
      : 'The action did not complete.',
  }
}
