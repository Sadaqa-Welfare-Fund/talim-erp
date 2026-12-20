/**
 * Self-registers the Notes tile, the first member of the `Records` section.
 *
 * `Records` is for things that ATTACH to the business entities rather than being
 * one — notes today, feedback and documents later. It is not a synonym for
 * notes, which is why the section is declared in `AppSidebar` rather than here:
 * a section that exists only while one module registers into it would vanish the
 * day that module is gated away.
 *
 * Gated read-or-manage, like every module tile, and the SAME gate the five Notes
 * tabs apply — so a caller sees notes in both places or in neither.
 *
 * OFF THE DASHBOARD HUB, and not by an exclusion written anywhere: the hub keeps
 * only tiles in the default section, so carrying `section` at all is what leaves
 * it out. The hub is the operational module gallery; Records is not one of those.
 *
 * NO POSITION IS DECLARED, and the omission is deliberate rather than pending:
 * `Records` holds this one tile, so there is nothing for a number to order, and
 * `ModuleTile` carries no ordering field to hold one. Both arrive together with
 * Documents — `documents` sorts before `notes` in the alphabetical scan of
 * `layers/*` that registration order follows, so that pair is the first place
 * position is observable, and it is the divergence
 * `tasks/plugins/register-tile.ts` predicted.
 *
 * `order: 1`, ADDED LATER AND FIXING A REAL BUG. This tile carried no number
 * while Documents carried `order: 2`, on the reasoning that a number was only
 * needed where the alphabet was wrong. The sort is
 * `(a.order ?? Infinity) - (b.order ?? Infinity)`, so an unnumbered tile sorts
 * to the END: Documents led and Notes followed — the exact opposite of what
 * Documents' own comment said its number was there to achieve.
 *
 * The lesson is in the mechanism: within a section, numbering ONE tile numbers
 * none. Either every member declares a position or no member does.
 */
import { srmViewPermissions } from '~~/layers/shared/composables/useSrmAccess'

export default defineNuxtPlugin(() => {
  registerModuleTiles({
    key: 'notes',
    label: 'Notes',
    // The icon the notes empty state already uses, rather than a new one — and
    // it collides with no existing tile.
    icon: 'i-lucide-messages-square',
    to: '/notes',
    section: 'Records',
    order: 1,
    anyPermission: srmViewPermissions('notes'),
  })
})
