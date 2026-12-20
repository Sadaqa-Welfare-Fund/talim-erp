/**
 * Identity/authz permission keys.
 *
 * The permission grammar is `<module>[:<resource>].<action>` — the COLON is what
 * introduces a resource segment, so module-level keys carry none:
 *   `srm:partners.read`  module + resource + action
 *   `srm.access`         module-level
 *   `authz.read`         module-level  ← this family
 *
 * So `authz:read` is malformed, not an alternate spelling. `hasPermission`
 * compares case-insensitively but does NOT normalize separators, so a colon here
 * matches nobody and silently disables whatever it gates. `frontend/docs/api.md`
 * says the same thing ("a dot, not a colon"); an earlier note here accused it of
 * documenting the colon form, which it does not.
 *
 * These sit OUTSIDE the `srm:<resource>.<action>` family that `srmPerm()` builds,
 * so they get their own constants rather than being forced through `SrmResource`.
 */

export const AUTHZ_READ = 'authz.read' as const
export const AUTHZ_MANAGE = 'authz.manage' as const

/**
 * The keys that grant VISIBILITY of anything authz owns — the directory, the
 * Roles tab, and the sidebar entries leading to them. Manage is included for the
 * same reason `useSrmAccess.canRead` includes it: someone who can manage authz
 * can certainly read it, and gating on the bare read key would lock out an admin
 * who happens not to carry it separately.
 *
 * That lockout is not hypothetical — it shipped. Four gates asked for
 * `authz.read` alone while this constant sat here with no call site.
 *
 * VISIBILITY ONLY. Writes ask for `AUTHZ_MANAGE` at their own call sites.
 */
export const AUTHZ_VIEW_PERMISSIONS: readonly string[] = [AUTHZ_READ, AUTHZ_MANAGE]

/**
 * The role the platform bootstraps with, and the only one the backend refuses to
 * delete.
 *
 * IT DECIDES FOUR THINGS, which is why it is declared rather than typed out at
 * each: the badge on the roles list, the badge on the directory's role chips,
 * the tint the user picker gives it, and the guard that explains the 403 when
 * somebody tries to delete it.
 *
 * The backend owns the value and could rename it. Written in four places, a
 * rename leaves three of them silently wrong — the badge vanishes, the tint
 * reverts, and the one role that cannot be deleted stops being marked as such.
 */
export const BOOTSTRAP_ROLE_KEY = 'platform-admin' as const
