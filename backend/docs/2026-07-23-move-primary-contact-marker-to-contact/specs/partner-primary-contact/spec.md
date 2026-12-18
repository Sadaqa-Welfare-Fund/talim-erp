## MODIFIED Requirements

### Requirement: A partner's primary contact is chosen through its own endpoint

The system SHALL expose `PUT /api/partners/{id}/primary-contact` carrying `{ contactId? }`, gated by
`srm:partners.manage`, which sets or clears the partner's primary contact and returns the whole partner. This
does not travel as a field on the partner profile update — it is a discrete decision with its own ownership rule,
like the approval, MoU and compliance endpoints.

The request carries the contact **id**; the response carries the contact **object**, per the representation
requirement below. The two are deliberately asymmetric: an id is the whole statement a write makes, while a
response is read to be displayed.

The decision is the partner's, but the record of it lives on the contact — see the marker requirement below. The
endpoint therefore writes contacts and not the partner, which is an implementation consequence rather than a
change to what the endpoint means.

When a `contactId` is **supplied**, the endpoint SHALL enforce contact ownership before setting the primary:

- if the contact does not exist, the request SHALL be rejected with a validation error;
- if the contact's partner is **null**, the contact SHALL be **adopted** — linked to this partner and made primary
  in the same command (committed atomically);
- if the contact already belongs to **this** partner, it SHALL simply be made primary;
- if the contact belongs to **another** partner, the request SHALL be rejected with a validation error (a contact
  belongs to one partner; it is not silently reassigned).

Setting a new primary SHALL clear the previous one in the same command, so a partner never has two. When the
contact named is already the primary, the command SHALL make no change at all — it SHALL NOT clear and re-mark,
which would raise two events and append two log rows for a request that changed nothing.

When `contactId` is **null**, the endpoint SHALL **clear** the primary — removing the marker without unlinking the
contact (the contact stays a contact of the partner). No new contact is loaded and no ownership rule runs on a
clear, though the contact currently holding the marker is.

Setting the primary contact to the value it already holds (including null → null) SHALL be a no-op.

#### Scenario: An unlinked contact is adopted and made primary

- **WHEN** the endpoint is called with a contact whose partner is null
- **THEN** the contact is linked to this partner and marked as its primary, both committed together, and the
  response carries the new primary contact as an object

#### Scenario: A contact already on this partner is made primary

- **WHEN** the endpoint is called with a contact already linked to this partner
- **THEN** the partner's primary contact becomes that contact, the link unchanged

#### Scenario: A contact of another partner is rejected

- **WHEN** the endpoint is called with a contact linked to a different partner
- **THEN** the request is rejected with a validation error and neither the partner nor the contact changes

#### Scenario: A missing contact is rejected

- **WHEN** the endpoint is called with a contact id that no contact matches
- **THEN** the request is rejected with a validation error

#### Scenario: A null contact id clears the primary

- **WHEN** the endpoint is called with a null contact id on a partner that has a primary
- **THEN** the partner's primary contact is cleared, the contact remains linked to the partner, and the change is
  logged

#### Scenario: Setting the same primary is a no-op

- **WHEN** the endpoint is called with the contact that is already the primary (or null when there is none)
- **THEN** the primary is unchanged and no activity-log row is appended

#### Scenario: Replacing the primary leaves only one

- **WHEN** a partner with a primary contact is given a different one
- **THEN** the previous contact is no longer primary and the partner has exactly one

### Requirement: Choosing the primary contact raises a domain event

The transition SHALL raise a domain event carrying the partner id, the contact id (**null when cleared**) and the
timestamp, unless the value is unchanged (a no-op raises nothing). The event SHALL have a same-module
`INotificationHandler`, so it dispatches on commit and the build succeeds.

The event is raised by the aggregate that holds the marker — the contact. Its handler SHALL write the partner's
activity row as well as the contact's: the partner's log is where a reader looks for this decision, and moving the
marker must not move the record of it.

#### Scenario: Changing the primary raises its event

- **WHEN** a partner's primary contact changes to a new contact
- **THEN** an event is registered carrying the partner id, the contact id and the timestamp

#### Scenario: The event has a handler

- **WHEN** the module is built
- **THEN** the event has a same-module handler, so the build succeeds and the event dispatches on commit

#### Scenario: The partner's log still records the decision

- **WHEN** a partner's primary contact changes
- **THEN** the partner's activity log gains its row, even though the aggregate that changed was the contact

## ADDED Requirements

### Requirement: The primary marker lives on the contact and cannot outlive the link

A partner SHALL NOT hold a pointer to its primary contact. The marker SHALL live on the contact, naming the
partner it is primary for, and a contact SHALL NOT be marked primary for a partner it is not linked to. The
database SHALL enforce that agreement rather than leaving it to whichever write path remembers it.

A pointer from the owner to a member of another aggregate can outlive what it points at: unlinking the contact,
or moving it to a different partner, leaves the pointer naming someone who is no longer there. With the marker on
the contact the two facts travel together — a contact that leaves takes its marker with it, and the leaving is a
single aggregate's business.

Consequently, changing a contact's partner SHALL clear its primary marker. A contact that moves from one partner
to another arrives unmarked; a contact that is unlinked keeps no marker for the partner it left.

At most one contact SHALL be marked primary for a given partner, and that SHALL be enforced by the database.

The marker is distinct from the contact's **type**. `ContactType.Primary` classifies the person — the hat they
wear — while the marker names which single contact a partner treats as its main one. A partner's primary contact
need not be typed `Primary`, and a contact typed `Primary` is not thereby anyone's marker. The two SHALL NOT be
conflated or derived from one another.

#### Scenario: Unlinking a primary contact clears the marker

- **WHEN** a contact that is its partner's primary is updated with a null partner
- **THEN** the contact is unlinked and is no longer anyone's primary, and the partner has no primary contact

#### Scenario: Moving a primary contact to another partner clears the marker

- **WHEN** a contact that is its partner's primary is updated to a different partner
- **THEN** it arrives at the new partner unmarked, and the previous partner has no primary contact

#### Scenario: The inconsistent state cannot be committed at all

- **WHEN** any writer attempts to leave a contact marked primary for a partner it is not linked to — through a
  handler, an import, or a statement issued by hand
- **THEN** the transaction is refused at commit

#### Scenario: Type and marker are independent

- **WHEN** a partner's primary contact is typed something other than `Primary`, or a contact typed `Primary` is
  not its partner's marked one
- **THEN** both are valid, and neither is derived from the other

#### Scenario: A partner cannot have two primaries

- **WHEN** a write attempts to mark a second contact primary for a partner that already has one
- **THEN** the database refuses it

#### Scenario: Unmarked contacts do not collide

- **WHEN** many contacts are linked to partners without being primary, or are unlinked entirely
- **THEN** none of them conflict with each other — only the marked ones are constrained
