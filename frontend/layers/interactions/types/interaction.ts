import type { UserRef } from '~~/layers/identity/types/access'

/**
 * The entity types the feed can carry, and the values `entityTypes` accepts.
 *
 * These are the backend's `SrmModule` names, spelled exactly. `Notes` and
 * `Documents` are members of that vocabulary and keep no activity log yet, so
 * selecting them returns nothing today and will start returning entries when
 * their logs land — with no change here.
 */
export const INTERACTION_ENTITY_TYPES = [
  'Campaigns',
  'Partners',
  'Contacts',
  'Projects',
  'Tasks',
  'Notes',
  'Documents',
] as const

export type InteractionEntityType = (typeof INTERACTION_ENTITY_TYPES)[number]

/**
 * One recorded act.
 *
 * `entityName` is the subject's name AS IT STANDS NOW — the server resolves it
 * when the feed is read rather than storing it when the act happened — and is
 * `null` when it could not be resolved. `description` is the opposite kind of
 * value: the text recorded at the time, unaltered. The pair is deliberate: the
 * name points at a record, the description is history.
 *
 * `actor` is absent for a row written with no user context — a background job,
 * or a caller the local user mirror had not yet seen.
 */
export interface InteractionEntry {
  id: string
  entityType: InteractionEntityType
  entityId: string
  entityName: string | null
  action: string
  description: string
  occurredOnUtc: string
  actor: UserRef | null
}

export interface InteractionPage {
  items: InteractionEntry[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/** One action code the logs hold, and which entity types record it. */
export interface InteractionAction {
  action: string
  entityTypes: InteractionEntityType[]
}
