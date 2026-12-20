## Context

The reported failure, reproduced end to end:

```
Felipe.PartnerId = Foundation          Foundation.PrimaryContactId = Felipe

PUT /api/contacts/{felipe} { partnerId: null }
   → UpdateContactCommandHandler validates only that the partner id exists
   → Contact.LinkToPartner(null) — no guard
   → Felipe.PartnerId = null          Foundation.PrimaryContactId = Felipe   ← dangling
```

`GET /api/partners/{foundation}` then renders Felipe by name as the primary contact of a partner he is not a
contact of, and `GET /api/contacts/{felipe}` reports no partner. Worse is reachable: the contact update permits
reassignment, so Felipe can move to a competitor while Foundation still advertises him.

Nothing catches it. `Partner.PrimaryContactId` has no foreign key — a key in both directions would close a
reference cycle — and the invariant lives only in `SetPartnerPrimaryContactCommandHandler`, which is not on this
path. The domain event `ContactPartnerLinkChangedDomainEvent` has exactly one handler: the activity log.

The shape of the bug is the shape of the model. `Partner.PrimaryContactId` is a pointer from an owner to a member
of another aggregate, and such a pointer can always outlive what it names.

`../sadaqa_erp` does not have this class of bug, and the reason is structural rather than careful:

```
sadaqa                              sadaqa (today)
AssetPicture.IsPrimary              Partner.PrimaryContactId
       ▲ marker on the member              │ pointer to another aggregate
       │ removed with it                   ▼ survives what it names
```

Searching sadaqa for an owner→member pointer (`Primary*Id`, `Default*Id`) returns nothing. `RemovePicture` takes
the marker away with the picture; `SetPrimaryPicture` throws `NotFoundException` for a url that is not already a
member. The dangling state is not reachable.

## Goals / Non-Goals

**Goals:**

- The reported state cannot be written, by any path, including ones that do not exist yet.
- The invariant is a single aggregate's business, not a coordination between two.
- The endpoint's contract does not move.

**Non-Goals:**

- Changing what the API accepts or returns. This is a model change behind an unchanged surface.
- Allowing a contact to be primary for several partners, or for a partner it does not belong to. The change
  settles the opposite, deliberately.
- Adding `primaryContactId` to partner creation. That was proposed on the pointer model and is redesigned on top
  of this one, afterwards.

## Decisions

### D1: The marker moves to the contact — but not as sadaqa's boolean

sadaqa's `IsPrimary` boolean works because pictures are value objects **inside** the aggregate: uniqueness is
enforced in memory by `AddPicture`. Contacts are their own aggregate and their own rows, so "one primary per
partner" would become a cross-row constraint, and the boolean form of it is a **partial** unique index:

```sql
CREATE UNIQUE INDEX ... ON "Contacts" ("PartnerId") WHERE "IsPrimaryForPartner";
```

Postgres cannot defer a partial unique index — only constraints can be deferred, and a constraint cannot carry a
`WHERE`. Moving the primary from contact A to contact B in one transaction would then depend on the order EF
emits its two updates, which EF does not guarantee. The literal imports a new failure mode.

The marker is therefore a nullable foreign key rather than a flag:

```sql
Contacts
  PartnerId            uuid NULL REFERENCES "Partners"
  PrimaryForPartnerId  uuid NULL REFERENCES "Partners"
  UNIQUE ("PrimaryForPartnerId") DEFERRABLE INITIALLY DEFERRED
  -- plus a deferred constraint trigger asserting
  --   PrimaryForPartnerId IS NULL OR PrimaryForPartnerId = PartnerId
  -- see D2: a CHECK cannot be used here
```

Nulls do not collide in Postgres, so the uniqueness is naturally scoped to the marked rows without a `WHERE`, and
being a plain constraint it can be deferred. This takes sadaqa's idea — the marker belongs to the member — and
drops its literal, which is what `mirror-design-system-not-structure` asks for in the other direction too.

### D2: The rule is a deferred constraint trigger, not a `CHECK`

A `CHECK` was the obvious form and it does not survive contact with the existing schema. `Contacts.PartnerId`
already carries `ON DELETE SET NULL` (`ContactConfiguration.cs:63`), and Postgres never defers a `CHECK`:

```
DELETE FROM "Partners" WHERE "Id" = Foundation
  ├─ RI action for FK on PartnerId           → UPDATE Contacts SET "PartnerId" = NULL
  │     row is now  PartnerId=NULL, PrimaryForPartnerId=Foundation
  │     CHECK evaluated here, per row        → violated → the DELETE fails
  └─ RI action for FK on PrimaryForPartnerId → never reached
```

Two foreign keys mean two referential actions, and Postgres does not promise their order. If the marker's action
happened to fire first the delete would succeed; the other way round it fails. A partner with a primary contact
would be deletable or not depending on trigger ordering — nondeterminism is worse than a consistent refusal, and
it would arrive through exactly the path the database rule exists to protect.

Deferring the rule to commit removes the window: by then both columns are null and the row is consistent. Postgres
defers constraint triggers, so the rule becomes:

**Corrected during implementation.** Deferring a constraint trigger defers *when it runs*, not *what it sees* —
`NEW` is a snapshot taken at the statement. A first version judged `NEW` and still failed the partner delete,
with its own message, because the queued call carried the half-updated row the first referential action left
behind. The function must **re-read** the row at commit and judge the current values, treating a row that is gone
as nothing to complain about. Task 4.5 existed to catch exactly this and did.

```sql
CREATE CONSTRAINT TRIGGER "contact_primary_marker_matches_link"
  AFTER INSERT OR UPDATE ON "Contacts"
  DEFERRABLE INITIALLY DEFERRED
  FOR EACH ROW EXECUTE FUNCTION ...   -- re-reads the row, then raises unless marker IS NULL OR marker = PartnerId
```

Alternatives that were considered and do not work:

- **Drop the second foreign key** and let the marker inherit integrity through the check. Does not help — the
  problem is the `CHECK` being evaluated mid-delete, not the second key.
- **Change `PartnerId` to `Restrict`** so no `SET NULL` fires. Contradicts `contact-persistence`, which requires
  that deleting a partner orphans its contacts rather than blocking.
- **Keep the `CHECK` and accept that partners with a primary contact cannot be deleted.** There is no delete
  endpoint today, so nothing would break now — but the failure would be an opaque constraint error at the moment
  someone adds one, and it would be order-dependent even then.

And the alternatives to a database rule at all:

- **Simple foreign key on `Partner.PrimaryContactId`.** Does not help. It asserts the row exists, and the contact
  does exist — it is merely no longer linked. The violated invariant is relational, not referential.
- **Composite foreign key** `(PrimaryContactId, Id) → Contacts(Id, PartnerId)`. Would work, and closes the
  reference cycle the original design avoided, now with a composite key and a mandatory `DEFERRABLE`.
- **A rule in `UpdateContactCommandHandler` only.** Six lines, fixes the reported path, and leaves the guarantee
  resting on every future write path remembering.

### D2a: The constraint tests assert which rule refused

Asserting that raw SQL threw *something* passes for a renamed column (`42703`), a renamed table (`42P01`) or a
foreign key the seed changed (`23503`). In each of those the statement never reaches the rule, and the suite
stays green while proving nothing — the failure mode these tests are most exposed to, since they name schema
objects in strings the compiler never checks. Renaming `PrimaryForPartnerId` would do it, and that rename also
breaks the trigger function itself, whose body references the column by name in text Postgres does not track.

So the negatives assert the SQL state: `23514` for the trigger, `23505` for the deferred unique constraint. The
helper catches only `PostgresException`, so a dropped connection fails the test instead of counting as a
successful rejection.

The constraint **name** is asserted only for the unique constraint, which names itself by being one. The
trigger's `RAISE` passes `ERRCODE` but no `CONSTRAINT`, and Postgres populates only the fields it is given, so a
check violation carries no name. Adding `CONSTRAINT = 'CK_Contacts_PrimaryMarkerMatchesLink'` would mean editing
a migration that is deliberately left alone — the raw SQL in it survives only as long as nobody regenerates, and
that is a cost to pay once rather than repeatedly. `23514` is unambiguous while `Contacts` carries exactly one
constraint trigger, and `BothDatabaseRulesArePresent` is what pins that it still does.

The open consequence is for `translate-persistence-constraint-violations` (7.2): keying a domain error off SQL
state plus constraint name needs that name, so that change will have to add the `CONSTRAINT` option itself, or
match on the state alone while only one trigger exists.

### D2b: What each half of the guarantee actually buys

Worth stating plainly, because it is easy to sell the database rule as the point of the change and it is not.

`Contact.LinkToPartner` clearing the marker closes every path through the application — which today is every path
there is. The deferred trigger closes writes that bypass the application: an import, a fix applied by hand, a
future service. That is the smaller half of the value and carries most of the machinery in this change.

The larger half is that the invariant becomes **local**. On the pointer model, fixing the bug forces
`UpdateContactCommandHandler` to load and write the `Partner` aggregate — two aggregates mutated in one command,
which the rest of the module avoids. That coordination disappears entirely, and it would justify the change on
its own if the database rule were dropped.

### D2c: Deleting a partner

Written now rather than discovered later, since the change makes the schema opinionated about it and no endpoint
deletes a partner today.

Deleting a partner SHALL remain permitted. Its contacts are orphaned by the existing `ON DELETE SET NULL` on
`PartnerId`, and the marker is cleared by the `SET NULL` on its own foreign key. The deferred trigger sees the row
only at commit, by which point both columns are null, so it does not object.

The behaviour is proved by issuing the `DELETE` directly against the database rather than through an endpoint —
there is none, and the point is that the schema is correct without one.

### D3: The endpoint keeps its route and gains no new rule

`PUT /api/partners/{id}/primary-contact` still takes `{ contactId? }` and still returns the whole partner. What
changes is that its handler writes contacts and not the partner: clear whoever currently holds the marker, then
mark the new one. The ownership rule — adopt an unlinked contact, refuse one belonging to another partner — is
unchanged, because it was never about where the marker was stored.

The oddity worth naming: a partner endpoint that mutates no partner. It stays a partner endpoint because it is a
partner's decision, and moving it under `/contacts` would make the caller assemble the decision from the wrong
side.

### D4: The event moves; the log does not

`PartnerPrimaryContactChangedDomainEvent` is raised by `Partner.SetPrimaryContact`, which ceases to exist. The
contact raises the event instead, and its handler writes **both** activity rows.

The alternative — letting the partner's log lose the entry — was rejected outright. The partner's log is where
someone looks to answer "when did our main contact change"; an implementation detail about which table holds a
column must not remove that. A contact-raised event writing a partner row is a same-module in-process write,
which is permitted, and it is the first of its kind here.

### D4a: One decision, two events — the partner's log counts decisions

Splitting the marker across two aggregates split the write in two: moving the primary from A to B clears A and
marks B, raising two events where the pointer model raised one. Writing a partner row per event made a switch
read as "Primary contact cleared." followed by "Primary contact set to B." — and since the command captures
`nowUtc` once and passes it to both, the two rows carry an **identical** `OccurredOnUtc`. Ordering the log by
timestamp cannot then say which is current, so the defect is not duplicate noise but an unreadable timeline.

`ClearPrimaryMarker` therefore takes an optional `supersededBy`, carried into the event as
`SupersededByContactId`, and the handler skips the partner row when it is set. The aggregate cannot infer this:
the successor is a different contact, marked after this one is cleared, so only the caller holding both halves
knows. It is deliberately event-only state — nothing about the contact changes, only what the decision log is
told.

Rejected alternatives:

- **Skip the partner row on every clear.** Two legitimate paths need it: the request that names no contact, and
  `LinkToPartner` taking a contact away from its partner. Both are decisions, with no successor to write them.
- **Deduplicate in the handler.** Notification handlers see one event at a time; the dispatcher exposes no view
  of the transaction's batch. It would be a guess about ordering, which is exactly what D5 refuses.
- **Mark B before clearing A.** Changes the event count not at all, and leans on the deferred constraint for a
  reason it was not chosen for.

The contact's log is untouched by this and keeps a row per marker move. The two logs answer different questions:
the contact's records what happened to a contact, the partner's records what the partner decided.

### D5: Both database rules are deferred by decision, not by observation

EF Core models neither a deferrable constraint nor a constraint trigger, so both go in through
`migrationBuilder.Sql(...)` and neither appears in the model snapshot. That is the cost, and it is paid once.

The deferral is **not** decided by trying it. A first draft of this change proposed running the
clear-one-mark-another case with a plain unique index to see whether EF's statement ordering broke it. That is
not evidence: the order EF emits updates within a batch is an implementation detail, not a contract, and an
observation that today's version happens to order them favourably says nothing about the next one, or about the
same version with a different change set. A test that passes for a reason the system does not promise is a test
that will fail on an unrelated day.

So the argument decides it. Two operations in this change touch a row-crossing rule mid-transaction — moving the
marker from one contact to another, and deleting a partner — and both are correct only when the rule is read at
commit. Both constraints are therefore `DEFERRABLE INITIALLY DEFERRED` from the start.

The alternative considered was forcing two `SaveChanges` from the handler so the order is explicit. It is not
available here: `EfRepository.SaveChangesAsync` is a deliberate no-op and `TransactionBehavior` owns the flush,
so a handler cannot sequence its own writes.

### D6: `ContactType.Primary` is a different thing and stays untouched

The module will carry two words that read the same on one aggregate:

- `ContactType.Primary` — the hat the person wears. A contact's own classification, alongside `Billing`,
  `Technical` and the rest.
- `Contact.PrimaryForPartnerId` — which single contact a partner treats as its main one.

They are not the same and must not be unified. A partner's primary contact need not have type `Primary`, and a
contact typed `Primary` is not automatically anyone's marker — a partner could have three contacts typed
`Primary` and mark none of them. Naming the marker after the relationship rather than after the word "primary"
alone is the mitigation available; the collision itself is inherited and not worth a rename of the SmartEnum.

## Risks / Trade-offs

- **A `CHECK` violation surfaces as a 500** → `DbUpdateException` is unmapped. The aggregate's own rule should
  mean the constraint never fires, so the 500 would only ever accompany an already-broken invariant — but the
  failure mode is ugly. `translate-persistence-constraint-violations` is proposed and parked for exactly this
  case; adopting a database-enforced invariant is the trigger it was waiting for.
- **A primary contact who is not a contact of the partner becomes impossible forever** → An external auditor or
  lawyer serving several partners cannot be anyone's primary without being linked. Deliberate: that description
  reads as a bug, not a feature. If it ever becomes a requirement, the answer is to model the link as its own
  entity, which is a larger change this one does not foreclose.
- **The partner aggregate loses a field it might want for a domain rule** → No rule on `Partner` reads
  `PrimaryContactId` today; it is projected and nothing more. If one appears it becomes a query rather than a
  field read.
- **A partner with no primary contact costs one query more than today** → The pointer could be read as absent
  without asking the database; a marker on another table cannot. `PartnerCatalogueNameResolver` currently
  short-circuits on `partner.PrimaryContactId is { } id`, and its test
  `NoPrimaryContact_IssuesNoContactRead` asserts exactly that zero-query path. Both go. One indexed lookup on a
  unique column is the price, and the test is rewritten to assert the new truth rather than deleted.
- **The primary-contact slice, its spec and both activity logs all move at once** → Unavoidable: the marker, the
  event and the log entry are one decision seen from three places. Splitting them would leave the module
  inconsistent between changes.
- **The model snapshot diverges from the database** (D5) → Contained to one constraint, and the pending-model
  check still passes because EF does not know to look for it. Task 4.3 confirms the constraint exists in the
  database rather than trusting the migration ran.

## Migration Plan

The app has never been deployed, no environment holds data, and the same call was already confirmed on the
migration-squash review thread. `Partners.PrimaryContactId` is dropped and `Contacts.PrimaryForPartnerId` added
with its constraints; the migration is regenerated rather than layered.

Existing local databases hold rows in the broken state — the reported Foundation/Felipe pair among them. They are
resolved by the database being rebuilt, not by a data fix, since the new `CHECK` would reject the current rows if
they were carried across. Task 4.4 confirms the rebuild rather than assuming it.

## Open Questions

- Whether `accept-primary-contact-on-partner-create` still makes sense on this model. It probably does — "create
  the partner and mark this contact" is one transaction either way — but the ownership rule is now expressed on
  the contact, so the earlier analysis of where it lives needs redoing before that change is written.
