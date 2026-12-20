import type { CatalogueKey } from '~~/layers/shared/types/catalogue'

/**
 * Every catalogue this app knows, described in ONE place.
 *
 * The screen's whole structure comes from here: which catalogues can be curated,
 * which are compiled into the backend, what fields each one takes, and how long
 * each field may be. A new catalogue is an entry, not a code change — with one
 * exception, recorded because it already caught us: a PARENTED catalogue needs
 * routes this registry cannot build. Cities are the only one, and they are
 * entered here for curation while their nested routes live in `CITY_ROUTES`.
 */

/** What a curated catalogue's rows carry beyond a name. */
export type CatalogueShape = 'name' | 'name+description' | 'name+code'

/**
 * What a ROW FORM needs to know, which is less than a catalogue entry carries.
 *
 * `CatalogueRowModal` reads exactly these five fields — never `key`, `route`,
 * `icon` or `usage`. Naming the subset lets a catalogue that is NOT in the
 * directory reuse the dialog without inventing a `CatalogueKey` for itself:
 * assessment criteria have no directory entry, and forcing one would put a key
 * into a union that means "a catalogue `GET /api/srm/catalogues` returns".
 *
 * Every `CuratedCatalogue` satisfies it, so the eleven callers are unchanged.
 */
export interface RowFormShape {
  label: string
  shape: CatalogueShape
  nameMax: number
  descriptionMax?: number
  nameIsUnique: boolean
}

export interface CuratedCatalogue {
  /**
   * TWO SPELLINGS, and NEITHER IS DERIVED FROM THE OTHER.
   *
   * The directory keys this catalogue `partnerType`; its admin routes spell it
   * `partner-types`. A camel-to-kebab-plus-plural derivation looks obvious and
   * breaks often enough to matter — `redFlag` is one word against `red-flags`'
   * two, and `country` pluralises to `countries`, not `countrys`.
   *
   * Written out for the same reason `layers/documents` keeps two literal owner
   * tables: the spellings are one character apart, and the wrong one produces a
   * request the server IGNORES rather than rejects — a query that quietly
   * matches nothing, or a route that 404s under a name that looks right.
   */
  key: CatalogueKey
  /** The admin route segment. Always plural, always kebab. */
  route: string

  label: string
  icon: string
  shape: CatalogueShape

  /**
   * This catalogue's OWN limit. They differ — 120 here, 200 there, 100 for
   * currencies — so a single shared constant would be wrong for most of them.
   */
  nameMax: number
  /** Only on `name+description`. */
  descriptionMax?: number

  /**
   * Whether a duplicate name can be refused before sending.
   *
   * True everywhere but currencies, which alone carry NO unique index on the
   * name: two currencies may both be called "Dollar" with different codes. A
   * client-side check there would refuse what the server accepts.
   */
  nameIsUnique: boolean

  /** Where this catalogue is consumed. See `CatalogueUsage`. */
  usage: CatalogueUsage

  /**
   * PRESENT ONLY ON A PARENTED CATALOGUE, and `city` is the only one.
   *
   * Its presence changes three things the eleven flat catalogues never needed:
   *
   *   • the admin list REQUIRES the parent as a query parameter — omitting it
   *     is a 400, because cities scale with their parents and an every-country
   *     page is not a browse anyone wants;
   *   • creation is NESTED under the parent, so the parent is chosen before the
   *     names are typed rather than alongside them;
   *   • the parent is IMMUTABLE. A city does not move between countries; a
   *     mis-filed one is retired and recreated. Nothing may offer a parent
   *     control on edit.
   *
   * The row form is unaffected — it never knew about parents — so the
   * immutability is satisfied by construction rather than by a rule somebody
   * has to remember.
   */
  parent?: {
    /** The directory key of the parent catalogue, for the chooser's options. */
    key: CatalogueKey
    /** What the chooser is called. */
    label: string
  }
}

/**
 * WHERE EACH CATALOGUE IS USED, in a sentence, shown above its rows.
 *
 * An administrator deciding whether to retire "Kenya" has no way to find out
 * what depends on it: nothing in the contract reports usage, and the refusal
 * that comes back from a foreign key arrives only after the attempt. This is the
 * cheap half of that answer — not a count of records, but the screens the values
 * reach, so the consequence of an edit is legible before it is made.
 *
 * WRITTEN FROM THE CALL SITES rather than from the catalogue's name. `tag` reads
 * like it belongs to everything and is bound only by tasks; `currency` sounds
 * financial and appears in exactly two places. Guessing here would produce
 * sentences that read plausibly and mislead.
 *
 * Kept to TWO LINES on the narrowest pane, and clamped there in the template, so
 * a long entry cannot push the table down the screen.
 */
type CatalogueUsage = string

/** The database catalogues an administrator maintains. */
export const CURATED_CATALOGUES: CuratedCatalogue[] = [
  // ── name only ──────────────────────────────────────────────────────────────
  { key: 'partnerType', route: 'partner-types', label: 'Partner types', icon: 'i-lucide-building-2', shape: 'name', nameMax: 120, nameIsUnique: true, usage: 'Used on the partner profile and the partner list filters, to say what kind of organisation a partner is.' },
  { key: 'projectType', route: 'project-types', label: 'Project types', icon: 'i-lucide-folder', shape: 'name', nameMax: 200, nameIsUnique: true, usage: 'Used when a project is created and edited, and on the project list filters.' },
  { key: 'redFlag', route: 'red-flags', label: 'Red flags', icon: 'i-lucide-flag', shape: 'name', nameMax: 120, nameIsUnique: true, usage: 'Used on the partner assessment and the partner filters, to record concerns raised about an organisation.' },
  { key: 'taskType', route: 'task-types', label: 'Task types', icon: 'i-lucide-square-check', shape: 'name', nameMax: 200, nameIsUnique: true, usage: 'Used when a task is created, and on the task list filters.' },
  { key: 'tag', route: 'tags', label: 'Tags', icon: 'i-lucide-tag', shape: 'name', nameMax: 200, nameIsUnique: true, usage: 'Used on tasks only, for grouping and filtering work that shares a theme.' },
  { key: 'language', route: 'languages', label: 'Languages', icon: 'i-lucide-messages-square', shape: 'name', nameMax: 120, nameIsUnique: true, usage: 'Used on contacts and on both list filters. Partner languages are derived from active contacts, never set directly.' },

  // ── name + description ─────────────────────────────────────────────────────
  { key: 'programArea', route: 'program-areas', label: 'Program areas', icon: 'i-lucide-network', shape: 'name+description', nameMax: 120, descriptionMax: 1000, nameIsUnique: true, usage: 'Used on the partner profile and filters, and on partner judgements, to say which areas of work a partner covers.' },
  { key: 'documentType', route: 'document-types', label: 'Document types', icon: 'i-lucide-folder-open', shape: 'name+description', nameMax: 120, descriptionMax: 1000, nameIsUnique: true, usage: 'Used when a document is uploaded and edited, and on the document list filters.' },

  // ── name + three-letter code ───────────────────────────────────────────────
  { key: 'country', route: 'countries', label: 'Countries', icon: 'i-lucide-globe', shape: 'name+code', nameMax: 120, nameIsUnique: true, usage: 'Used on partners, contacts and projects, and on the list filters for all three. The most widely bound catalogue here.' },
  { key: 'campaignType', route: 'campaign-types', label: 'Campaign types', icon: 'i-lucide-megaphone', shape: 'name+code', nameMax: 200, nameIsUnique: true, usage: 'Used on the campaign form and the campaign list. Its code also composes the project code.' },
  // The one exception, and the reason `nameIsUnique` exists as a field at all.
  { key: 'currency', route: 'currencies', label: 'Currencies', icon: 'i-lucide-dollar-sign', shape: 'name+code', nameMax: 100, nameIsUnique: false, usage: 'Used on project budgets and on partner bank accounts. Nowhere else.' },

  // ── parented ───────────────────────────────────────────────────────────────
  // The only one. See `parent` on `CuratedCatalogue` for what its presence
  // changes, and `CITY_ROUTES` for the two routes this registry cannot build.
  { key: 'city', route: 'cities', label: 'Cities', icon: 'i-lucide-map-pin', shape: 'name', nameMax: 120, nameIsUnique: true, parent: { key: 'country', label: 'Country' }, usage: 'Used on partner addresses, contacts and projects. A city belongs to one country and cannot be moved between them.' },
]

/**
 * The eleven catalogues defined in CODE — SmartEnums, closed sets compiled into
 * the backend.
 *
 * NO ROUTE, and that absence is the point rather than an omission: there is no
 * admin endpoint for any of them, so nothing here can add, rename or retire one.
 * They are listed because they are real catalogues an administrator sees in
 * every status filter, and because someone hunting for "task status" needs to
 * find it and read WHY it cannot be edited — rather than search, find nothing,
 * and assume the screen is incomplete.
 */
export const CODE_CATALOGUES: {
  key: CatalogueKey
  label: string
  icon: string
  usage: CatalogueUsage
}[] = [
  { key: 'riskLevel', label: 'Risk levels', icon: 'i-lucide-triangle-alert', usage: 'Used on the partner assessment and the partner list, to grade how much risk an organisation carries.' },
  { key: 'partnerStatus', label: 'Partner statuses', icon: 'i-lucide-building-2', usage: 'Used on the partner list, to follow a partner from draft through to approval.' },
  { key: 'programAreaRole', label: 'Program area roles', icon: 'i-lucide-network', usage: 'Used on partner judgements, where each program area a partner works in carries a role. No screen offers it as a picker yet.' },
  { key: 'dueDiligenceStatus', label: 'Due diligence statuses', icon: 'i-lucide-shield', usage: 'Used on the partner assessment, to record how far the checks on an organisation have progressed.' },
  { key: 'contactType', label: 'Contact types', icon: 'i-lucide-id-card', usage: 'Used on the contact form, to say what kind of contact a person is.' },
  { key: 'contactChannel', label: 'Contact channels', icon: 'i-lucide-send', usage: 'Used on the contact form, to record how a person prefers to be reached.' },
  { key: 'campaignStatus', label: 'Campaign statuses', icon: 'i-lucide-megaphone', usage: 'Used on the campaign list, to follow a campaign through its lifecycle.' },
  { key: 'projectStatus', label: 'Project statuses', icon: 'i-lucide-folder', usage: 'Used on the project list, and on the project panels shown under partners and campaigns.' },
  { key: 'projectPriority', label: 'Project priorities', icon: 'i-lucide-flag', usage: 'Used when a project is created and edited, and on the project list.' },
  { key: 'taskStatus', label: 'Task statuses', icon: 'i-lucide-square-check', usage: 'Used on the task list, and on the task panels shown under partners, contacts, projects and campaigns.' },
  { key: 'taskPriority', label: 'Task priorities', icon: 'i-tabler-flag-filled', usage: 'Used when a task is created, and on the task list.' },
]

/** The curated catalogue for a key, or `undefined` when it is code-defined. */
export function curatedByKey(key: string): CuratedCatalogue | undefined {
  return CURATED_CATALOGUES.find((c) => c.key === key)
}

/**
 * The exact pattern the server validates a code against: three letters, no more
 * and no fewer. Applied in the browser so a two-letter code is refused instantly
 * rather than round-tripped for.
 */
export const CODE_PATTERN = /^[A-Za-z]{3}$/
