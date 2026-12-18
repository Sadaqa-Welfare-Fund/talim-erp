## Why

A contact was unlinked from its partner through `PUT /api/contacts/{id}` with a null `partnerId`, and the
partner kept pointing at it as its primary contact. The partner now displays, by name, a primary contact that
is not one of its contacts — and the same contact can then be linked to a **different** partner while the first
still advertises them. Nothing rejects it: the contact's own update validates only that the partner exists.

Neither spec covers it. `partner-primary-contact` specifies clearing the primary from the partner's side
("removing the marker without unlinking the contact"); nothing says what becomes of the marker when the contact
walks away. It is a gap, not a violation.

The gap exists because of how the relationship is modelled. `Partner.PrimaryContactId` is a pointer from the
owner to a member of another aggregate, and it carries no foreign key — deliberately, since a key in both
directions would close a reference cycle. So the invariant "my primary contact is one of my contacts" is
enforceable only by convention, in whichever handlers remember it.

`../sadaqa_erp` never has this class of bug, and a search there for an owner→member pointer (`Primary*Id`,
`Default*Id`) returns nothing. It marks the member instead: `AssetPicture.IsPrimary`. Removing the picture
removes the marker with it; `SetPrimaryPicture` refuses a url that is not already a member. The dangling state
cannot be written.

## What Changes

- `Partner.PrimaryContactId` is **removed**. The marker moves to the contact as
  `Contact.PrimaryForPartnerId`, a nullable foreign key to `Partners` alongside the existing `PartnerId`.
- A **deferred constraint trigger** makes the reported bug unrepresentable: the marker is either null or equal
  to the contact's partner, checked at commit. Unlinking a contact that is a primary, or moving it to another
  partner without clearing the marker, is refused by the database — through any path, including a future import
  job or a manual statement.

  It is deliberately **not** a `CHECK`. Postgres never defers a `CHECK`, and `Contacts.PartnerId` already carries
  `ON DELETE SET NULL`: deleting a partner fires one referential action per foreign key, in an order Postgres
  does not promise, and a `CHECK` evaluated between them sees a row whose partner is already null while its
  marker is not. A partner with a primary contact would become deletable or undeletable depending on trigger
  order. Deferring to commit is what makes both columns null before the rule is read.
- `Contact.LinkToPartner` clears the marker whenever the partner changes, so the invariant holds in the
  aggregate as well as in the schema. What was a cross-aggregate coordination becomes a local rule.
- A `UNIQUE` constraint on `PrimaryForPartnerId` keeps one primary per partner. Postgres does not conflate
  nulls, so unlinked and non-primary contacts do not collide. Declared `DEFERRABLE INITIALLY DEFERRED` so that
  moving the primary from one contact to another inside one transaction does not depend on the order EF emits
  its updates.
- `PUT /api/partners/{id}/primary-contact` keeps its route, its policy, its ownership rule and its response.
  Its handler now writes only to contacts: it clears the partner's current primary and marks the new one.
- The domain event moves with the marker: `Contact` raises it, and its handler writes to **both** activity logs
  — the partner's, which is the log a reader looks at for this decision, and the contact's.
- The partner read path resolves the primary contact by querying for the marker rather than following a
  pointer. This costs **one query more** than today for a partner that has no primary contact: the pointer could
  be read as absent without asking the database, and a marker on another table cannot. One indexed lookup on a
  unique column, and the test asserting today's zero-query path is rewritten rather than kept.

Deleting a partner is specified rather than left to be discovered: the delete stays permitted, its contacts are
still orphaned by the existing `ON DELETE SET NULL`, and the marker is cleared by the same action. No endpoint
deletes a partner today, which is exactly why the behaviour is written now — the first one to arrive should find
the rule already made.

`ContactType.Primary` is untouched and unrelated. A contact's **type** is the hat the person wears; the marker is
which contact a partner treats as its main one. A partner's primary contact need not be of type `Primary`, and a
contact of type `Primary` is not automatically anyone's marker. The two words collide; the concepts do not.

Deliberately excluded: modelling the link as its own entity (`PartnerContact { PartnerId, ContactId, IsPrimary }`).
That would allow a contact to serve several partners, which is a product question nobody has asked. This change
settles the opposite: a partner's primary contact is necessarily one of its contacts, enforced by the database.

## Capabilities

### Modified Capabilities

- `partner-primary-contact`: the endpoint's contract is unchanged, but where the marker lives, what raises the
  event, and the invariant that the primary is always a linked contact all change.
- `contact-persistence`: the requirement stating `Partner.PrimaryContactId` has no foreign key is replaced —
  there is no such column. The contact gains a second foreign key to `Partners`, a deferred constraint trigger
  tying the marker to the link, and a deferred unique constraint.
- `partner-activity-log`: the `PrimaryContactChanged` row is now written from a contact-raised event.

### New Capabilities

None.

## Impact

- `Domain/Partners/Aggregates/Partner.cs` — `PrimaryContactId`, `SetPrimaryContact` and
  `PartnerPrimaryContactChangedDomainEvent` removed.
- `Domain/Contacts/Aggregates/Contact.cs` — `PrimaryForPartnerId`, its setter, and the marker cleared inside
  `LinkToPartner`.
- `Infrastructure/Persistence/Configurations/` — the column and its foreign key on `ContactConfiguration`, the
  removal on `PartnerConfiguration`. **The constraint trigger and the deferred unique constraint are raw SQL in
  the migration**, invisible to EF and absent from the model snapshot. Both are firsts in this repository, which
  has no check constraint, no filtered index and no hand-written constraint today.
- `SetPartnerPrimaryContact` slice — the handler writes contacts, not the partner.
- `PartnerCatalogueNameResolver` — resolves the primary by marker.
- `IContactRepository` — a read for "the contact marked primary for this partner".
- Activity-log event handlers on both sides.
- **Migration**: `Partners.PrimaryContactId` dropped, `Contacts.PrimaryForPartnerId` added with its
  constraints. The app has never been deployed and no environment holds data, so the migration is regenerated
  rather than layered — the same call already confirmed on the migration-squash review thread.
- API surface: unchanged. The request still takes `{ contactId? }`, the response still carries
  `primaryContact`. This is a model change, not a contract change.

## Notes

A constraint violation surfaces as `DbUpdateException`, which nothing maps — the caller would receive a 500. The
aggregate keeps the invariant so the constraint should never fire, but it is a backstop whose failure mode is
currently ugly. `translate-persistence-constraint-violations` is proposed and parked for exactly this; adopting
a database-enforced invariant is the trigger it was waiting for.

The bulk of the guarantee is the aggregate, not the database. `Contact.LinkToPartner` clearing the marker closes
every path that goes through the application — which is every path that exists. The deferred trigger closes the
one that does not: a statement issued outside the application. Worth having, and worth being honest that it is
the smaller half of the value while carrying most of the machinery.
