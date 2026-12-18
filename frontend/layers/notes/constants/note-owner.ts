import type { Note, NoteOwnerIds, NoteOwnerKind } from '../types/note'
import { entity } from '~~/layers/shared/theme/tokens'

/**
 * Collapses a note's POLYMORPHIC owner into one renderable reference.
 *
 * A note attaches to exactly one of partner / campaign / project / contact /
 * task. Every consumer needs the same four things — which kind, what to call it,
 * which icon, where it links — so the resolution lives here as a pure function
 * rather than as five copies of the same `v-if` ladder.
 *
 * The twin of `task-owner.ts`, which does this for a task's four owners. NOT
 * shared with it, and not by oversight: `access.ts` states the rule the app
 * chose — each layer owns the shape of the references it reads. The two tables
 * agree today on four of five icons and are free to diverge without either
 * layer's consent.
 *
 * (`task-owner.ts` opens by calling a task's owner "the only reference in this
 * app whose target type varies per row". True when it was written; this file is
 * the second.)
 *
 * The backend guarantees exactly one owner, so the fixed check order below is
 * never load-bearing in practice. It exists so a malformed row degrades to a
 * single reference instead of rendering five or throwing.
 */

export interface NoteOwner {
  kind: NoteOwnerKind
  id: string
  name: string
  /** PrimeIcon matching the module's sidebar tile, so the kind reads at a glance. */
  icon: string
  /**
   * Tailwind classes tinting this kind — from the theme's `entity` palette, a
   * CATEGORICAL axis with no semantic meaning. The chip and the counts card for
   * a kind share it, so the colour alone identifies the kind at a glance.
   */
  classes: string
  /** The owning record's existing detail route. */
  to: string
}

/**
 * Per-kind presentation + routing. Icons mirror each module's sidebar tile, and
 * `fallback` names the record when a caller has the kind but not the name — the
 * create modal's locked banner, which runs before the note exists.
 */
const OWNER_META: Record<
  NoteOwnerKind,
  { icon: string, path: string, fallback: string, classes: string }
> = {
  partner: { icon: 'i-lucide-building-2', path: '/partners', fallback: 'this partner', classes: entity.partner },
  campaign: { icon: 'i-lucide-megaphone', path: '/campaigns', fallback: 'this campaign', classes: entity.campaign },
  project: { icon: 'i-lucide-folder', path: '/projects', fallback: 'this project', classes: entity.project },
  contact: { icon: 'i-lucide-id-card', path: '/contacts', fallback: 'this contact', classes: entity.contact },
  task: { icon: 'i-lucide-square-check', path: '/tasks', fallback: 'this task', classes: entity.task },
}

/** The order owners are checked in. Fixed, so a malformed row resolves stably. */
const OWNER_ORDER: readonly NoteOwnerKind[] = ['partner', 'campaign', 'project', 'contact', 'task']

/**
 * Kind → icon and placeholder name, for consumers that know their owner kind up
 * front and have no note to resolve — `NoteCreateModal`'s banner names the record
 * a note is ABOUT TO attach to, before that note exists. Derived from the same
 * table so the icon someone sees while writing matches the one they see after.
 */
export const NOTE_OWNER_META: Record<NoteOwnerKind, { icon: string, fallback: string }> = {
  partner: { icon: OWNER_META.partner.icon, fallback: OWNER_META.partner.fallback },
  campaign: { icon: OWNER_META.campaign.icon, fallback: OWNER_META.campaign.fallback },
  project: { icon: OWNER_META.project.icon, fallback: OWNER_META.project.fallback },
  contact: { icon: OWNER_META.contact.icon, fallback: OWNER_META.contact.fallback },
  task: { icon: OWNER_META.task.icon, fallback: OWNER_META.task.fallback },
}

/**
 * The kinds, in the order a picker should offer them. Hand-ordered rather than
 * derived from the record's key order, which is not a promise TypeScript makes.
 *
 * NOT `readonly`: the pickers hand it to USelectMenu's `:items`, typed as a
 * mutable array (`T[]`), and a readonly array is not assignable to it. The immutability would have to be given up at the one
 * call site instead, which is worse than not claiming it here.
 */
export const NOTE_OWNER_KINDS: {
  kind: NoteOwnerKind
  name: string
  icon: string
  classes: string
}[] = [
  { kind: 'partner', name: 'Partner', icon: OWNER_META.partner.icon, classes: OWNER_META.partner.classes },
  { kind: 'campaign', name: 'Campaign', icon: OWNER_META.campaign.icon, classes: OWNER_META.campaign.classes },
  { kind: 'project', name: 'Project', icon: OWNER_META.project.icon, classes: OWNER_META.project.classes },
  { kind: 'contact', name: 'Contact', icon: OWNER_META.contact.icon, classes: OWNER_META.contact.classes },
  { kind: 'task', name: 'Task', icon: OWNER_META.task.icon, classes: OWNER_META.task.classes },
]

/**
 * The five owner id fields of a write, with exactly one set.
 *
 * Lives here because TWO stores build it now — the panel store, which writes
 * against the record its feed is showing, and the list store, which writes
 * against a record the caller picked. Five fields assigned in two places is five
 * chances for the pair to drift.
 *
 * THE ONLY CONSTRUCTOR of `NoteOwnerIds`. Taking one `kind` and one `id` is what
 * makes zero owners and two owners unreachable rather than merely discouraged —
 * both are 400s from the endpoint, and neither is expressible through this
 * signature.
 */
export function noteOwnerIds(kind: NoteOwnerKind, id: string): NoteOwnerIds {
  // The cast is the seam. Each field below is `string | null` to the compiler,
  // which cannot see that `kind` decides exactly one of them — the very fact the
  // union encodes. Asserting it HERE, in the one function that builds the shape,
  // is what lets every call site have it checked.
  return {
    partnerId: kind === 'partner' ? id : null,
    campaignId: kind === 'campaign' ? id : null,
    projectId: kind === 'project' ? id : null,
    contactId: kind === 'contact' ? id : null,
    taskId: kind === 'task' ? id : null,
  } as NoteOwnerIds
}

/**
 * The note's owner. `null` is DEFENSIVE, not a state the API can hand out: the
 * endpoint refuses a write with no owner, so every note it returns resolves
 * here.
 *
 * Returning `null` rather than throwing keeps a row written before that rule
 * tightened — or one reaching the client some other way — rendering as a note
 * with an unreadable owner instead of taking the whole feed down. Callers show
 * the placeholder; nobody should design a feature around reaching it.
 */
export function noteOwner(note: Note): NoteOwner | null {
  for (const kind of OWNER_ORDER) {
    const ref = note[kind]
    if (!ref) continue
    const meta = OWNER_META[kind]
    return { kind, id: ref.id, name: ref.name, icon: meta.icon, classes: meta.classes, to: `${meta.path}/${ref.id}` }
  }
  return null
}
