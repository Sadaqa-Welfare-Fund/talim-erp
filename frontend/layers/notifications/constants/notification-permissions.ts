/**
 * Notification permission keys — the third family in this app, alongside SRM
 * (`srm-permissions.ts`) and authz (`authz-permissions.ts`).
 *
 * DECLARED, NEVER WRITTEN INLINE, and the reason is sharper here than "typos
 * are bad". `hasPermission` is EXACT membership over the caller's flat list
 * (`layers/shared/utils/permission-checks.ts`), so a mistyped key throws
 * nothing and logs nothing — it returns `false`. The bell does not render, and
 * the symptom is indistinguishable from the backend never granting the
 * permission. Failing closed is the safe direction and the hardest to diagnose.
 *
 * THE TWO KEYS HAVE DIFFERENT SHAPES ON PURPOSE, following the split this repo
 * already documents: module ACCESS takes a dot and no resource, a RESOURCE
 * permission takes a colon.
 *
 *     srm.access                    notifications.access
 *     srm:partners.manage           notifications:preferences.manage
 *
 * Both arrive in the same flat list `GET /api/identity/me` returns, which
 * `useMyAccess` already caches in `useState` for the session — so gating any of
 * this costs no additional request.
 *
 * NOTE for anyone who has read the earlier hand-written notification guide
 * alongside this: it warns of a "dev super-admin bypass in useMyAccess". There
 * is none in this repository, and `docs/api.md` claims none either.
 * `hasPermission` is a single `.some()` with no role branch, and `platform-admin`
 * holds every permission by carrying them all in the list rather than by
 * bypassing the check.
 */

/** Admits a caller to the bell, the dropdown and the inbox. */
export const NOTIFICATIONS_ACCESS = 'notifications.access'

/**
 * Admits a caller to CHANGE their channel preferences. Reading them needs only
 * `NOTIFICATIONS_ACCESS` — a caller's own settings are their own information,
 * and withholding the display would hide the state governing their inbox.
 */
export const NOTIFICATIONS_PREFERENCES_MANAGE = 'notifications:preferences.manage'
