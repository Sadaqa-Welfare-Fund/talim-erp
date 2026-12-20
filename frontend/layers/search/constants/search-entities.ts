import { entity, entityDot, entityIcon } from '~~/layers/shared/theme/tokens'
import type { SrmResource } from '~~/layers/shared/constants/srm-permissions'
import type { SearchEntityType } from '../types/search'

/**
 * What the palette and the results page need per entity type: the words, the
 * icon, the module colour and the permission that lets a reader open it. The
 * colours are the shared module palette (`tokens.ts`), unchanged, so a partner
 * reads blue here as everywhere. Icons match each module's nav tile.
 */
export interface SearchEntityMeta {
  /** Singular, for reading beside one record. */
  readonly label: string
  /** Plural, for a type chip or a facet. */
  readonly plural: string
  readonly icon: string
  /** Chip classes (tint + text). */
  readonly colour: string
  /** Solid fill, for a mark with nothing inside it. */
  readonly dot: string
  /** Text colour for the module's name or icon. */
  readonly ink: string
  /** The resource whose READ permission lets this reader open the type; null for an unknown type. */
  readonly resource: SrmResource | null
}

export const SEARCH_ENTITY_META: Record<SearchEntityType, SearchEntityMeta> = {
  Partners: { label: 'Partner', plural: 'Partners', icon: 'i-lucide-building-2', colour: entity.partner, dot: entityDot.partner, ink: entityIcon.partner, resource: 'partners' },
  Contacts: { label: 'Contact', plural: 'Contacts', icon: 'i-lucide-id-card', colour: entity.contact, dot: entityDot.contact, ink: entityIcon.contact, resource: 'contacts' },
  Campaigns: { label: 'Campaign', plural: 'Campaigns', icon: 'i-lucide-megaphone', colour: entity.campaign, dot: entityDot.campaign, ink: entityIcon.campaign, resource: 'campaigns' },
  Projects: { label: 'Project', plural: 'Projects', icon: 'i-lucide-folder', colour: entity.project, dot: entityDot.project, ink: entityIcon.project, resource: 'projects' },
  Tasks: { label: 'Task', plural: 'Tasks', icon: 'i-lucide-square-check', colour: entity.task, dot: entityDot.task, ink: entityIcon.task, resource: 'tasks' },
  Notes: { label: 'Note', plural: 'Notes', icon: 'i-lucide-messages-square', colour: entity.notes, dot: entityDot.notes, ink: entityIcon.notes, resource: 'notes' },
  Documents: { label: 'Document', plural: 'Documents', icon: 'i-lucide-folder-open', colour: entity.documents, dot: entityDot.documents, ink: entityIcon.documents, resource: 'documents' },
}

/**
 * Neutral stand-in for a type this build has never heard of: the wire value is
 * unvalidated JSON, and one unmapped row should lose its colour, not the page.
 */
const UNKNOWN_META: Omit<SearchEntityMeta, 'label' | 'plural'> = {
  icon: 'i-lucide-circle-help',
  colour: 'bg-surface-100 text-surface-500 dark:bg-surface-800 dark:text-surface-400',
  dot: 'bg-surface-400 dark:bg-surface-500',
  ink: 'text-surface-500 dark:text-surface-400',
  resource: null,
}

/** The meta for a type, total over any string. Prefer this to indexing the record. */
export function searchEntityMeta(entityType: string): SearchEntityMeta {
  return (
    SEARCH_ENTITY_META[entityType as SearchEntityType] ?? {
      ...UNKNOWN_META,
      label: entityType,
      plural: entityType,
    }
  )
}
