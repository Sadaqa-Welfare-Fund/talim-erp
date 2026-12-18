import type { CatalogueItem } from '~~/layers/shared/types/catalogue'
import type { ModuleStatistics, StatusBucket } from '~~/layers/shared/types/statistics'

/**
 * An embedded reference on a note: id + display name.
 *
 * Declared locally rather than shared with `TaskRef` / `UserRef` / `ProjectRef`,
 * following the duplication the app chose deliberately — `access.ts` states the
 * rule: each layer owns the shape of the references it reads.
 */
export interface NoteRef {
  id: string
  name: string
}

/**
 * A document as a note carries it — enough to name it, pick its icon, size it and download it from
 * `/api/documents/{id}/content`. Not the full `Document`: owner and uploader belong to the documents surface.
 */
export interface NoteAttachment {
  id: string
  title: string
  originalFileName: string
  /** Sniffed from the bytes, so it is safe to choose an icon or preview from. */
  contentType: string
  sizeBytes: number
  documentType: { id: string, name: string }
}

/**
 * The follow-up task a note caused: id, title and status.
 *
 * THREE FIELDS WHERE `NoteRef` HAS TWO, and the third is why this type exists
 * rather than reusing that one. A reader asking "was this followed up?" is
 * asking whether the follow-up is still outstanding — an id and a title cannot
 * say, and a chip that showed only a title would send them to the task to find
 * out what a status could have told them in place.
 */
export interface NoteFollowUpRef {
  id: string
  title: string
  /** The task's status as `{ id, name }` — the id is the stable member name. */
  status: { id: string, name: string }
}

/**
 * The kinds of record a note can hang off. EXACTLY ONE is set, on every note the
 * API will produce: a write carrying none and a write carrying two are refused
 * by the same 400, and an all-zeroes Guid counts as none rather than as a value.
 *
 * `task` is the fifth and the odd one: it is the only owner that itself has an
 * owner (`note → task → project → partner`). The owner is one scalar column, so
 * a partner-wide roll-up that reaches its tasks' notes is not expressible —
 * worth knowing before anyone promises it.
 */
export type NoteOwnerKind = 'partner' | 'campaign' | 'project' | 'contact' | 'task'

/**
 * The five list parameters that name an owner. Narrower than
 * `keyof NotesListParams` on purpose: a caller merging ids into one of these
 * needs to know it is holding a `string[]`, which the full key union cannot say
 * — it also spans `search` and the date bounds.
 */
export type NoteOwnerFilterParam =
  | 'partnerIds'
  | 'campaignIds'
  | 'projectIds'
  | 'contactIds'
  | 'taskIds'

/**
 * The list filter parameter each owner kind drives. Kept beside the kind so
 * adding one later cannot forget the mapping.
 */
export const NOTE_OWNER_FILTER: Record<NoteOwnerKind, NoteOwnerFilterParam> = {
  partner: 'partnerIds',
  campaign: 'campaignIds',
  project: 'projectIds',
  contact: 'contactIds',
  task: 'taskIds',
}

/**
 * A note, from `GET /api/notes` — and from `POST /api/notes`, which returns the
 * same shape. There is only ONE note DTO: ten fields, none expensive, so a
 * list row has nothing to omit and no summary form exists.
 *
 * `body` is prose, up to 2000 characters. It is the note.
 */
export interface Note {
  id: string
  body: string
  /**
   * Always present, always named. The backend resolves the display name when its
   * user mirror has the row and falls back to the id as a string when it does
   * not — so a consumer never has to decide what to render.
   */
  author: NoteRef
  partner: NoteRef | null
  campaign: NoteRef | null
  /** `name` is the project's TITLE. */
  project: NoteRef | null
  contact: NoteRef | null
  /**
   * The note's OWNER, when it is a task — *this note is about that task*.
   *
   * ⚠ Not to be confused with `followUp`, which points the opposite way: *that
   * task follows up on this note*. A note can carry either and never both — the
   * one that can carry `task` is exactly the one the API refuses a follow-up.
   *
   * `name` is the task's TITLE, as with `project`.
   */
  task: NoteRef | null
  /**
   * Whether the note describes something that went wrong.
   *
   * Rendered, never filtered on: the endpoint exposes no parameter for it and
   * the statistics carry no bucket, so a control that appeared to narrow by it
   * would narrow nothing.
   */
  isIncident: boolean
  /**
   * Whether writing this note called for someone to chase it.
   *
   * WHAT THE NOTE RECORDED AT THE TIME — not "does a follow-up task exist". The
   * pair with `followUp` is deliberate and the two are NOT derivable from each
   * other; see `followUp`.
   */
  followUpRequired: boolean
  /**
   * The task this note caused, or null when none exists.
   *
   * ⚠ NULL WITH `followUpRequired: true` IS A REAL STATE, not an inconsistency
   * to smooth over. It means a follow-up was called for and the task that
   * answered it is no longer there. The flag is what the note said when it was
   * written; this is what exists now. Rendering such a note as one that needed
   * nothing would rewrite the record — the API spec states the pairing
   * explicitly for that reason.
   *
   * Carries a STATUS, unlike every other reference on a note, because the
   * question a reader has is whether the follow-up is still outstanding, which
   * an id and a title cannot answer.
   */
  followUp: NoteFollowUpRef | null
  /**
   * The tags the note was written with, by name. FIXED AT CREATION like the rest of a note: there is no tag edit.
   * A tag retired since still appears — the note is a record of what was said.
   */
  tags: CatalogueItem[]
  /**
   * The documents attached at creation, in the order they were sent. FIXED like the tags.
   *
   * ALWAYS AN ARRAY, and empty for two different reasons the reader cannot tell apart: the note has none, or the
   * caller lacks a documents permission and the list was not resolved. A document removed since drops out.
   */
  documents: NoteAttachment[]
  createdOnUtc: string
  /**
   * ⚠ A RAW identifier, unlike `author`, and PERMANENTLY so. The two carry the
   * same user for different reasons: `author` is a DOMAIN field — who wrote
   * this — and the backend resolves it because a human is meant to read it;
   * `createdBy` is the audit column an interceptor stamps, and nothing resolves
   * it.
   *
   * This once said it "waits on the pending backend change that names audit
   * references across every module at once". That change came and did the
   * opposite: it named the actor on the activity trails and left the audit
   * columns raw by design, side by side. There is nothing to wait for.
   *
   * Nothing renders this, and nothing should — read `author` instead.
   */
  createdBy: string | null
}

/**
 * The paged envelope. The request takes `pageNumber` while the response names it
 * `page` — the same asymmetry every other list in this app carries.
 *
 * `totalCount` reflects the FILTER, not the page: it and the items come from one
 * specification, so the count and the page can never describe different queries.
 */
/**
 * `GET /api/notes/statistics` — the counts behind the stats strip. No
 * parameters; see `ModuleStatistics` for the shared rules.
 *
 * THREE FIELDS, and one of them is outside the arithmetic.
 *
 * `total` is the READ-VISIBLE population: every note any read can reach. That is
 * the line, NOT how terminal a state looks — an archived campaign counts in its
 * module's total because it is still readable, while a retracted note does not
 * count here because no read reaches it. Notes is the first soft-deletable
 * module in the app, which is where that distinction stops being theoretical.
 *
 * `retracted` counts notes OUTSIDE `total`. It is bounded by nothing in this
 * response, it is not a subset of anything, and `total + retracted` is not a
 * quantity anyone asked for. Never add it, never show it as a share, and label
 * it by the STATE that hides those rows rather than by the rows themselves.
 *
 * `byOwnerKind` is a CLOSED axis with no backing column — a `CASE` over the five
 * owner foreign keys, with members, order and names from a type that persists
 * nothing. The server derives `total` FROM it, so `sum(byOwnerKind) === total`
 * holds by construction rather than by two queries agreeing.
 *
 * FIVE MEMBERS HERE, FOUR IN TASKS. A note can be written against a task; a task
 * does not hang off a task. `NoteOwnerKind` and `TaskOwnerKind` are therefore
 * separate — a shared five-member set would make tasks publish a `Task` bucket
 * that is permanently zero, asserting something false about that model. Same
 * rule `note-owner.ts` already follows for the presentation table.
 *
 * Bucket ids arrive CAPITALISED (`Partner`) while `NoteOwnerKind` is lower-case;
 * the mapping is explicit at the call site rather than assumed.
 *
 * No `byAuthor` axis and no `authored` counter: a user is an aggregate instance
 * (no bucket ceiling) and the author reference is mandatory (the count would
 * always equal `total`). No tally either — a note has no multi-valued reference.
 */
export interface NoteStatistics extends ModuleStatistics {
  /** Notes hidden from every read. OUTSIDE `total` — see above. */
  retracted: number
  /** CLOSED and DERIVED — Partner, Campaign, Project, Contact, Task. */
  byOwnerKind: StatusBucket[]
}

export interface NotePage {
  items: Note[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/**
 * The notes query, modelling the endpoint's FULL filter set even though the
 * panel drives only one owner array.
 *
 * `search`, `authorUserIds` and the date window are unexposed by design: a panel
 * scoped to one record at five per page does not need them yet. They are modelled
 * so surfacing one later reshapes nothing — the same discipline `TasksListParams`
 * kept, which paid for itself four times over.
 *
 * WITHIN one array the values are OR: two ids in `partnerIds` match either
 * partner.
 *
 * THE FIVE OWNER ARRAYS ALSO OR WITH **EACH OTHER**, and this comment used to
 * say the opposite — that ANDing `partnerIds` with `campaignIds` "matches
 * nothing at all" and that "there is no widening combination here". Both the
 * `note-api` capability and `NotesListSpecification` say otherwise, in one
 * `Where`:
 *
 *   "Naming two owner kinds returns both — the notes owned by that partner and
 *    the notes written against that task are all returned."
 *
 * The reasoning behind the old text was sound and its conclusion was inverted:
 * an owner IS one scalar column, which is precisely why ANDing the five would be
 * unsatisfiable — so the server ORs them instead of returning an empty page for
 * every multi-kind request. `useNotesListStore` records a real "too many notes"
 * bug report from a caller who expected the AND.
 *
 * The author filter and the date window still AND, restricting the owner group
 * as a whole: a note really can be written by one person about one partner.
 *
 * The widening spans only the kinds a caller NAMES. It does not reach through
 * ownership — a note owned by a task belonging to a named partner stays
 * unreturned, which is why a surface wanting a partner's contacts' notes has to
 * name those contacts' ids.
 */
export interface NotesListParams {
  /** Substring over the body, case-insensitive. */
  search?: string
  authorUserIds?: string[]
  partnerIds?: string[]
  campaignIds?: string[]
  projectIds?: string[]
  contactIds?: string[]
  taskIds?: string[]
  /**
   * A DATE, `YYYY-MM-DD`, inclusive — not a timestamp; the endpoint binds
   * `DateOnly`. Use `useAppFormatters().toIsoDate()`, never `toISOString()`.
   */
  createdFrom?: string
  /** A DATE, `YYYY-MM-DD`, inclusive. See `createdFrom`. */
  createdTo?: string
  /** AND: a note must carry every listed tag, unlike the owner/author filters, which OR. Max 50. */
  tagIds?: string[]
  pageNumber: number
  pageSize: number
}

/**
 * The five owner id fields of a write, in the ONLY five shapes the endpoint
 * accepts: one `string`, four `null`.
 *
 * A UNION rather than five independently nullable fields, and that is the whole
 * point of the shape. The endpoint refuses a write with no owner and a write
 * with two owners under the same 400, so five nullable fields would describe
 * payloads the API rejects and let a caller build one. `noteOwnerIds()` is the
 * single place this is constructed; anyone assembling it by hand gets a compile
 * error where they used to get a runtime 400.
 *
 * All five keys stay REQUIRED in every branch: omitting one is as wrong as
 * setting two, and an explicit `null` says "not this kind" where an absent key
 * would only say "not written yet".
 */
export type NoteOwnerIds = {
  [K in NoteOwnerKind]: {
    [P in NoteOwnerKind as `${P}Id`]: P extends K ? string : null
  }
}[NoteOwnerKind]

/**
 * The `POST /api/notes` body. Two things: the prose, and one owner id.
 *
 * NO `authorUserId`. It used to be here, and it was the one write in the SRM
 * that named its own actor — the server now reads `ICurrentUserContext`, the
 * same source this aggregate's DELETE compares against for the author-only rule.
 * That single origin is what makes the rule sound rather than conventional:
 * there is no forged note that only its victim can retract.
 *
 * Sending the field anyway still succeeds — JSON ignores an unknown key — which
 * is precisely why it had to be deleted rather than left. A payload the server
 * silently drops is a payload nobody notices is a lie.
 *
 * The owner half is `NoteOwnerIds`, so exactly one identifier is expressible —
 * the API's invariant carried in the type rather than in a comment above it.
 *
 * The server's validator reports the identifier as `PartnerId` whichever pair
 * arrives, which is worth knowing when reading a 400.
 */
export type CreateNotePayload = {
  /** Required, trimmed, at most 2000 characters. */
  body: string
  /**
   * Whether the note describes something that went wrong. Defaults to false
   * server-side, so omitting it is the same as sending false.
   */
  isIncident?: boolean
  /**
   * Ask for a follow-up task, created in the SAME transaction as the note.
   *
   * ONE NULLABLE OBJECT, not five optional fields on this payload, and the
   * endpoint's own contract is shaped the same way for the same reason: five
   * would let a caller build a body naming three of them, which the API refuses,
   * and would make "is a follow-up wanted?" something answered by counting keys
   * rather than by looking at one.
   *
   * ABSENT MEANS ABSENT. A request carrying `followUp: {}` or a half-filled
   * object is not a request for no follow-up — it is a 400. Anything that stops
   * wanting one must delete the key.
   *
   * REFUSED when the note's owner is a `taskId`: a task cannot own a task, so
   * there is no owner for the follow-up to inherit.
   */
  followUp?: CreateNoteFollowUp
  /**
   * The note's tags — chosen now or never, a note being append-only. Each must exist and be active (a retired tag
   * is refused). Max 50. Absent means untagged.
   */
  tagIds?: string[]
  /**
   * Documents to attach, in the order they should be listed — uploaded first, one by one, through
   * `POST /api/documents`. Each must exist and not be removed; it may be filed against ANY record. Max 10.
   * Sending any needs a documents permission on top of `notes.manage` (403 otherwise). Absent means none.
   */
  documentIds?: string[]
} & NoteOwnerIds

/**
 * The follow-up half of a note write — everything a task needs that the note
 * does not already answer.
 *
 * NO OWNER: the server copies the note's. NO DESCRIPTION: the note is it, and
 * the created task stores a link back rather than a copy of the prose. NO TAGS:
 * those belong to the task surface.
 */
export interface CreateNoteFollowUp {
  /** Required, at most 200 characters — the task's own title bound. */
  title: string
  /**
   * ⚠ A full ISO TIMESTAMP, not a date — unlike `createdFrom` / `createdTo` on
   * `NotesListParams`, which bind `DateOnly` and take `YYYY-MM-DD`. Two date
   * shapes on one API, and this is the one that must carry a time: a date-only
   * value serialises to midnight, which east of UTC has already passed for most
   * of the working day, so a follow-up entered as due today would arrive
   * overdue. Use `toISOString()` here and `toIsoDate()` there.
   */
  dueAt: string
  /** Required, from the task type catalogue. */
  taskTypeId: string
  /** Required, and must name an ACTIVE user. */
  assigneeUserId: string
  /**
   * Optional. Absent means `Medium`, the task endpoint's own default. The server
   * never derives this from `isIncident` — whatever is sent is what is recorded.
   */
  priority?: string
}

/**
 * Everything a note write carries beyond its body and its owner.
 *
 * SHARED BY BOTH STORES, unlike almost everything else in this layer. The panel
 * and list `create` methods stay separate because they reload different surfaces
 * — that difference is documented at both — but the payload they build is the
 * same payload, and letting it drift is the one way two `create` methods can
 * genuinely hurt. One type is what holds them together where it matters while
 * leaving them apart where it matters.
 *
 * Optional throughout: a caller writing a plain note passes nothing.
 */
export interface NoteWriteOptions {
  isIncident?: boolean
  /** Absent means no follow-up. See `CreateNotePayload.followUp`. */
  followUp?: CreateNoteFollowUp
  /** The note's tags. Empty or absent means untagged; see `CreateNotePayload.tagIds`. */
  tagIds?: string[]
  /** Attached documents, in order. Empty or absent means none; see `CreateNotePayload.documentIds`. */
  documentIds?: string[]
}

/** The API's own limit on a note body. */
export const NOTE_BODY_MAX = 2000
