import { entity, entityDot, entityIcon } from '~~/layers/shared/theme/tokens'
import type { SrmResource } from '~~/layers/shared/constants/srm-permissions'
import type { InteractionEntityType } from '../types/interaction'

/**
 * What the feed needs to know about each entity type, in one table.
 *
 * THREE FACTS THAT ALWAYS TRAVEL TOGETHER: the module's colour, where its
 * records live, and which permission lets a reader open one. Splitting them into
 * three lookups would mean three places to edit when a module joins the feed,
 * and three chances to add a colour without a route.
 *
 * THE COLOUR IS THE MODULE PALETTE, unchanged. `entity` in the theme tokens
 * declares its first job as exactly this surface — "on a surface mixing modules,
 * the hue says which one" — and until this page existed, nothing in the app
 * mixed all of them. A partner reads blue here because a partner reads blue
 * everywhere.
 *
 * THE PERMISSION IS NOT THE FEED'S. `srm:interactions.read` grants no resource,
 * so a reader can legitimately see that a partner was edited without being
 * entitled to open that partner. `resource` is what the entry's link is gated
 * on, on top of the feed's own key — see `InteractionEntry.vue`.
 *
 * NOTES AND DOCUMENTS carry a colour and a permission but NO ROUTE, and the
 * absence is correct rather than pending: they have detail pages for neither.
 * They are in the backend's entity-type vocabulary and keep no activity log yet,
 * so the feed cannot currently carry one — and when it can, an entry about a
 * note will name the note and link nowhere, which is what a note is.
 */
export interface InteractionEntityMeta {
  /** Chip/marker classes from the shared module palette. */
  readonly colour: string
  /**
   * The same hue as a solid fill, for a mark with nothing inside it.
   * <see cref="colour"/> is a chip: on an empty element its foreground half is
   * inert and the remaining tint does not reach the 3:1 a non-text cue needs.
   */
  readonly dot: string
  /** Text colour for the module's name, the text half of `colour`. */
  readonly ink: string
  /** The record's detail page, or null where the module has none. */
  readonly route: ((id: string) => string) | null
  /**
   * The resource whose READ permission lets this reader open the record, or null
   * for a type this build does not know — there being no permission to name for a
   * module that did not exist when this shipped.
   */
  readonly resource: SrmResource | null
}

export const INTERACTION_ENTITY_META: Record<InteractionEntityType, InteractionEntityMeta> = {
  Partners: { colour: entity.partner, dot: entityDot.partner, ink: entityIcon.partner, route: (id) => `/partners/${id}`, resource: 'partners' },
  Contacts: { colour: entity.contact, dot: entityDot.contact, ink: entityIcon.contact, route: (id) => `/contacts/${id}`, resource: 'contacts' },
  Campaigns: { colour: entity.campaign, dot: entityDot.campaign, ink: entityIcon.campaign, route: (id) => `/campaigns/${id}`, resource: 'campaigns' },
  Projects: { colour: entity.project, dot: entityDot.project, ink: entityIcon.project, route: (id) => `/projects/${id}`, resource: 'projects' },
  Tasks: { colour: entity.task, dot: entityDot.task, ink: entityIcon.task, route: (id) => `/tasks/${id}`, resource: 'tasks' },
  Notes: { colour: entity.notes, dot: entityDot.notes, ink: entityIcon.notes, route: null, resource: 'notes' },
  Documents: { colour: entity.documents, dot: entityDot.documents, ink: entityIcon.documents, route: null, resource: 'documents' },
} as const

/**
 * What an entity type this build has never heard of renders as: a neutral marker,
 * no route, no permission to check. The same shape `activityMarker` gives an
 * unmapped action, and the same reasoning — a feed that meets one unknown value
 * should lose that row's colour, not the page.
 */
const UNKNOWN_ENTITY: InteractionEntityMeta = {
  colour: 'bg-surface-100 text-surface-500 dark:bg-surface-800 dark:text-surface-400',
  // Solid, like the seven, so an unknown type reads as a module without a hue
  // rather than as a gap where a mark should be.
  dot: 'bg-surface-400 dark:bg-surface-500',
  ink: 'text-surface-500 dark:text-surface-400',
  route: null,
  resource: null,
}

/**
 * The meta for an entity type, falling back to a neutral, unlinked marker.
 *
 * <strong>A FUNCTION RATHER THAN THE BARE RECORD, and that is the whole point.</strong>
 * `entityType` is typed as a closed union built from this very table, so the
 * compiler proves every lookup total — while the value itself arrives as JSON that
 * nothing validates on the way in. The guarantee is real at build time and fiction
 * at runtime, and the day the backend adds an eighth `SrmModule` with an activity
 * log is the day the two disagree.
 *
 * Indexing the record directly is what made that disagreement a `TypeError` in a
 * render function: `meta.colour` in the template and the destructure behind the
 * subject link both dereference it, there is no error boundary over the feed, and
 * Vue answers a render throw with the error page. One unmapped row took the screen.
 *
 * So the record is not the accessor. Reaching for `INTERACTION_ENTITY_META[x]`
 * remains possible, but every caller goes through here instead — the same move
 * `activityMarker` makes for actions, one file over.
 */
export function interactionEntityMeta(entityType: string): InteractionEntityMeta {
  return INTERACTION_ENTITY_META[entityType as InteractionEntityType] ?? UNKNOWN_ENTITY
}

/**
 * The singular noun for a type, for reading beside one record.
 *
 * The API's names are plural because they name MODULES — the filter selects
 * "Partners", the set. An entry is about one of them, and "Partner · Acme
 * Relief" reads where "Partners · Acme Relief" does not. Spelled out rather than
 * de-pluralised by rule, because the rule would be a regex maintained for seven
 * known words.
 */
export const INTERACTION_ENTITY_LABEL: Record<InteractionEntityType, string> = {
  Partners: 'Partner',
  Contacts: 'Contact',
  Campaigns: 'Campaign',
  Projects: 'Project',
  Tasks: 'Task',
  Notes: 'Note',
  Documents: 'Document',
} as const
