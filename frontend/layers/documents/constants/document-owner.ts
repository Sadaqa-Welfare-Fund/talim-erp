import type { Document, DocumentOwnerKind } from '../types/document'
import { entity } from '~~/layers/shared/theme/tokens'

/**
 * Collapses a document's POLYMORPHIC owner into one renderable reference.
 *
 * The third of these — `task-owner.ts` does it for a task's four owners,
 * `note-owner.ts` for a note's five. NOT shared with either: `access.ts` states
 * the rule the app chose, that each layer owns the shape of the references it
 * reads. The three tables agree today and are free to diverge without each
 * other's consent.
 *
 * WHERE THIS ONE DIFFERS: a document ALWAYS has exactly one owner. The API
 * refuses zero and refuses two. A note may legally have none, so `noteOwner`
 * returns `NoteOwner | null` and its callers render a "Not linked" chip; nothing
 * here should.
 *
 * The check order below is therefore not about choosing among several — it is
 * about degrading predictably if the guarantee is ever broken. See `documentOwner`.
 */

export interface DocumentOwner {
  kind: DocumentOwnerKind
  id: string
  name: string
  /** PrimeIcon matching the module's sidebar tile, so the kind reads at a glance. */
  icon: string
  /** Tailwind classes from the theme's `entity` palette — the owner's MODULE colour. */
  classes: string
  /** The owning record's existing detail route. */
  to: string
}

/** Per-kind presentation + routing. Icons mirror each module's sidebar tile. */
const OWNER_META: Record<
  DocumentOwnerKind,
  { icon: string, path: string, classes: string, fallback: string }
> = {
  partner: { icon: 'i-lucide-building-2', path: '/partners', classes: entity.partner, fallback: 'this partner' },
  campaign: { icon: 'i-lucide-megaphone', path: '/campaigns', classes: entity.campaign, fallback: 'this campaign' },
  project: { icon: 'i-lucide-folder', path: '/projects', classes: entity.project, fallback: 'this project' },
  contact: { icon: 'i-lucide-id-card', path: '/contacts', classes: entity.contact, fallback: 'this contact' },
  task: { icon: 'i-lucide-square-check', path: '/tasks', classes: entity.task, fallback: 'this task' },
}

/**
 * Kind → icon and a placeholder name, for consumers that know the kind up front
 * and have no document to resolve — the upload modal's locked banner, which
 * names the record a document is ABOUT TO attach to, before that document
 * exists. Derived from the same table so the icon someone sees while uploading
 * matches the one they see afterwards.
 */
export const DOCUMENT_OWNER_META: Record<DocumentOwnerKind, { icon: string, fallback: string }> = {
  partner: { icon: OWNER_META.partner.icon, fallback: OWNER_META.partner.fallback },
  campaign: { icon: OWNER_META.campaign.icon, fallback: OWNER_META.campaign.fallback },
  project: { icon: OWNER_META.project.icon, fallback: OWNER_META.project.fallback },
  contact: { icon: OWNER_META.contact.icon, fallback: OWNER_META.contact.fallback },
  task: { icon: OWNER_META.task.icon, fallback: OWNER_META.task.fallback },
}

/** The order owners are checked in. Fixed, so a malformed row resolves stably. */
const OWNER_ORDER: readonly DocumentOwnerKind[] = ['partner', 'campaign', 'project', 'contact', 'task']

/** The kinds, in the order a picker should offer them. */
export const DOCUMENT_OWNER_KINDS: {
  kind: DocumentOwnerKind
  name: string
  icon: string
}[] = [
  { kind: 'partner', name: 'Partner', icon: OWNER_META.partner.icon },
  { kind: 'campaign', name: 'Campaign', icon: OWNER_META.campaign.icon },
  { kind: 'project', name: 'Project', icon: OWNER_META.project.icon },
  { kind: 'contact', name: 'Contact', icon: OWNER_META.contact.icon },
  { kind: 'task', name: 'Task', icon: OWNER_META.task.icon },
]

/**
 * The document's owner.
 *
 * RETURNS NULL ONLY ON A BROKEN ROW. Every document has exactly one owner by
 * API guarantee — zero is a 400 on write and cannot exist in storage — so a null
 * here means the contract was violated, not that the caller should render an
 * "unowned" state. Callers may show a dash; they should not build a UI around it.
 *
 * That is the whole difference from `noteOwner`, which returns null for a state
 * that is legal and expected.
 */
export function documentOwner(doc: Document): DocumentOwner | null {
  for (const kind of OWNER_ORDER) {
    const ref = doc[kind]
    if (!ref) continue
    const meta = OWNER_META[kind]
    return {
      kind,
      id: ref.id,
      name: ref.name,
      icon: meta.icon,
      classes: meta.classes,
      to: `${meta.path}/${ref.id}`,
    }
  }
  return null
}
