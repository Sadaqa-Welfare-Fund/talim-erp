## ADDED Requirements

### Requirement: Contacts are reachable through a CRUD surface

The system SHALL expose endpoints to create a contact, read one by id, list them, replace one in full, and move
one through its lifecycle.

Reads SHALL require `srm:contacts.read`; writes SHALL require `srm:contacts.manage`. Both keys SHALL be declared
in the module's permission manifest — the manifest is the only place a policy name is verifiable, endpoint policy
registration being a runtime call that no static check can see.

A failure SHALL be mapped to a problem response by the shared result mapper rather than by a hand-rolled status
switch.

#### Scenario: Creating a contact

- **WHEN** an authorized user posts a valid contact
- **THEN** the contact is persisted and the response carries it whole, including its references

#### Scenario: Reading a contact

- **WHEN** an authorized user requests a contact by id
- **THEN** the response carries the contact whole

#### Scenario: Reading a contact that does not exist

- **WHEN** a contact id matches no row
- **THEN** the system responds not-found

#### Scenario: Unauthorized read denied

- **WHEN** a user without `srm:contacts.read` requests a contact
- **THEN** the system denies the request

#### Scenario: Unauthorized write denied

- **WHEN** a user without `srm:contacts.manage` posts a contact
- **THEN** the system denies the request

### Requirement: Every response carrying a full contact carries its references

Any endpoint returning a full contact SHALL return that contact's country and language references as they are
stored — including the endpoints whose own mutation touches no reference. A write that changes a job title still
returns the whole contact, and must return it truthfully.

An empty reference set in a response SHALL mean the contact has no such references, never that they were not
loaded. The two are indistinguishable to a consumer, so the system SHALL NOT produce the second.

A reference SHALL come back with its name alongside its id, so a client is not required to hold the catalogue to
read the response.

#### Scenario: A lifecycle transition returns the references untouched

- **WHEN** a contact referencing languages has its status changed
- **THEN** the response carries those language references

#### Scenario: References carry their names

- **WHEN** a contact referencing a country and two languages is read
- **THEN** each reference carries its id and its display name

### Requirement: Creating a contact accepts the core plus the optional profile

A create SHALL require a name, contact type, email, phone, country and city, and SHALL accept the optional
profile — job title, WhatsApp, emergency contact, languages, additional emails and phones, the partner link, and
an initial status.

Format and closed-set membership SHALL be rejected before the handler runs. Reference existence SHALL be checked
in the handler against each referenced aggregate's own repository, reporting the first that fails: an unknown
country, language or partner id is a validation failure, not a database error.

The preferred channel at create SHALL be restricted to Email or Phone and SHALL default to Email. The rejection
SHALL be produced by validation, the aggregate's guard being the backstop for a caller that bypasses the
pipeline.

#### Scenario: Unknown country id rejected as a validation failure

- **WHEN** a create names a country id that no catalogue row matches
- **THEN** the request is rejected with a validation error naming the field, and nothing is persisted

#### Scenario: Unknown partner id rejected as a validation failure

- **WHEN** a create names a partner id that no partner matches
- **THEN** the request is rejected with a validation error naming the field

#### Scenario: WhatsApp preferred at create is rejected

- **WHEN** a create names WhatsApp as the preferred channel
- **THEN** the request is rejected with a validation error, a newborn contact carrying no WhatsApp number

#### Scenario: Preferred channel defaults to Email

- **WHEN** a create supplies no preferred channel
- **THEN** the contact is created preferring Email

#### Scenario: Invalid email format rejected

- **WHEN** a create supplies a malformed email
- **THEN** the request is rejected with a validation error and no contact is created

### Requirement: Editing a contact replaces it in full

The system SHALL expose one full-replace edit. The supplied values become the contact's complete state and an
omitted optional value clears it.

A contact has one authority — every field states what the contact *is* — so there is no second edit surface. This
is the point on which it departs from a partner, whose edit is split because its assessment is a different
author's statement about it.

The preferred channel SHALL be **required** on the edit and SHALL accept any of the three channels. It cannot be
cleared, being non-nullable, and defaulting it would silently reset a contact's preference whenever a client
omitted the field.

Status SHALL NOT be settable through the edit.

#### Scenario: Omitted optional value is cleared

- **WHEN** a contact with a job title is replaced by a payload carrying none
- **THEN** the contact has no job title

#### Scenario: Languages replaced in full

- **WHEN** a contact referencing two languages is replaced by a payload naming one of them and a new one
- **THEN** the contact references exactly the two supplied

#### Scenario: A missing preferred channel is rejected

- **WHEN** an edit omits the preferred channel
- **THEN** the request is rejected with a validation error rather than defaulting the preference

#### Scenario: Preferring an empty channel is rejected

- **WHEN** an edit names WhatsApp as preferred while supplying no WhatsApp number
- **THEN** the request is rejected and the contact is unchanged

#### Scenario: Status is not settable through the edit

- **WHEN** an edit is submitted for a contact
- **THEN** the contact's status is whatever it was, the edit having no way to express one

### Requirement: The lifecycle moves through its own endpoint

The system SHALL expose a dedicated endpoint to move a contact's status, naming the target state. The legal
moves SHALL be enforced by the aggregate, and an illegal move SHALL be rejected as a bad request.

Lifecycle is a guarded state machine, so it does not travel in the full-replace edit: a status field echoed back
from a read and never touched by the user would either revive a suspended contact by accident or force the
handler to compare-and-ignore.

#### Scenario: Suspending an active contact

- **WHEN** the status endpoint is called with Suspended for an Active contact
- **THEN** the contact becomes Suspended and the response carries the whole contact

#### Scenario: Illegal transition rejected

- **WHEN** the status endpoint is called with Suspended for an Inactive contact
- **THEN** the request is rejected as a bad request and the status is unchanged

#### Scenario: Unknown status rejected

- **WHEN** the status endpoint is called with a value naming no status
- **THEN** the request is rejected with a validation error

### Requirement: The contacts list is filtered, paged and counted

The list SHALL accept a name search and filters by status, contact type, countries, languages and linked
partner, SHALL return a page defined by a page number and size ordered by name, and SHALL carry a total count
reflecting the filters rather than the page.

Filtering by languages SHALL narrow — contacts referencing **every** supplied language. Filtering by countries
SHALL widen — contacts whose country is **any** of those supplied. The asymmetry follows the cardinality: a
contact has many languages and exactly one country, so a conjunction over countries would be unsatisfiable and
empty every multi-value page.

A list item SHALL carry the names of the references it shows. Resolving them SHALL NOT change the list's query
shape by reaching into a link table.

#### Scenario: Language filter narrows

- **WHEN** the list is filtered by two language ids
- **THEN** only contacts referencing both are returned

#### Scenario: Country filter widens

- **WHEN** the list is filtered by two country ids
- **THEN** contacts from either are returned, and the result is not empty

#### Scenario: Count reflects the filter, not the page

- **WHEN** a filtered list is requested with a page size smaller than the number of matches
- **THEN** the total count is the number of matching contacts

#### Scenario: Filters combine

- **WHEN** the list is filtered by a country set and a language set together
- **THEN** only contacts satisfying both filters are returned
