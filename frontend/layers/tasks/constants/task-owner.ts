import type { TaskListItem } from '../types/task'
import { entity } from '~~/layers/shared/theme/tokens'

/**
 * Collapses a task's POLYMORPHIC owner into one renderable reference.
 *
 * A task attaches to EXACTLY ONE of partner / campaign / project / contact — the
 * only reference in this app whose target type varies per row, and mandatory, so
 * the `null` return below is a defensive branch rather than a real state. Every consumer needs the same four things (which kind, what to call it,
 * which icon, where it links), so the resolution lives here as a pure function
 * rather than three copies of the same v-if ladder: this table's "Related to"
 * cell, and — once they exist — the detail header and the form's "Attach to"
 * control.
 *
 * The backend guarantees at most one owner, so the fixed check order below is
 * never load-bearing in practice. It exists so a malformed row degrades to a
 * single link instead of rendering four or throwing.
 */

export type TaskOwnerKind = 'partner' | 'campaign' | 'project' | 'contact'

export interface TaskOwner {
  kind: TaskOwnerKind
  id: string
  name: string
  /** PrimeIcon matching the module's sidebar tile, so the kind reads at a glance. */
  icon: string
  /**
   * Tailwind classes tinting this kind — from the theme's `entity` palette, the
   * MODULE colour. A "Related to" cell mixes owner kinds, so the hue alone says
   * which one before the label is read.
   */
  classes: string
  /** The owning record's existing detail route. */
  to: string
}

/** Per-kind presentation + routing. Icons mirror each module's sidebar tile. */
const OWNER_META: Record<TaskOwnerKind, { icon: string, path: string, classes: string }> = {
  partner: { icon: 'i-lucide-building-2', path: '/partners', classes: entity.partner },
  campaign: { icon: 'i-lucide-megaphone', path: '/campaigns', classes: entity.campaign },
  project: { icon: 'i-lucide-folder', path: '/projects', classes: entity.project },
  contact: { icon: 'i-lucide-id-card', path: '/contacts', classes: entity.contact },
}

/** The order owners are checked in. Fixed, so a malformed row resolves stably. */
const OWNER_ORDER: readonly TaskOwnerKind[] = ['partner', 'campaign', 'project', 'contact']

/**
 * Just the icons, for consumers that know their owner kind up front and have no
 * task to resolve — the create modal's locked banner, which names the record the
 * task is being attached to before that task exists. Derived from the same table
 * so the icon a caller sees while creating matches the one they see afterwards.
 */
export const OWNER_ICONS: Record<TaskOwnerKind, string> = {
  partner: OWNER_META.partner.icon,
  campaign: OWNER_META.campaign.icon,
  project: OWNER_META.project.icon,
  contact: OWNER_META.contact.icon,
}

/**
 * The task's owner.
 *
 * Returns `null` only if a row arrives with all four references empty, which the
 * contract refuses: an owner is mandatory on create and on update. Callers still
 * render the missing-value placeholder for it, as the cheapest way to survive a
 * row that should not exist — but it is a guard, not a state the product has.
 */
export function taskOwner(task: TaskListItem): TaskOwner | null {
  for (const kind of OWNER_ORDER) {
    const ref = task[kind]
    if (!ref) continue
    const meta = OWNER_META[kind]
    return { kind, id: ref.id, name: ref.name, icon: meta.icon, classes: meta.classes, to: `${meta.path}/${ref.id}` }
  }
  return null
}
