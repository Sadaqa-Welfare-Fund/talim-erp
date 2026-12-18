## MODIFIED Requirements

### Requirement: Creating a contact accepts the core plus the optional profile

A create SHALL require a name, contact type, email, phone, country and city, and SHALL accept the optional
profile — job title, WhatsApp, emergency contact, languages, additional emails and phones, and the partner link.
A create SHALL NOT accept an initial activeness: a contact is always born active.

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

#### Scenario: A new contact is active

- **WHEN** a contact is created
- **THEN** it is active, no create input having been able to express otherwise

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

Activeness SHALL NOT be settable through the edit.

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

#### Scenario: Activeness is not settable through the edit

- **WHEN** an edit is submitted for a contact
- **THEN** the contact's `IsActive` flag is whatever it was, the edit having no way to express one

### Requirement: Activeness moves through its own endpoint

The system SHALL expose a dedicated endpoint to set a contact's activeness, carrying the target `IsActive`
boolean. The endpoint SHALL activate the contact when `IsActive` is true and deactivate it when false, and SHALL
return the whole contact. It follows the `SetSupplierActive` shape (a `POST .../active` with a `{ IsActive }`
body), not a status-name move.

Activeness does not travel in the full-replace edit: a flag echoed back from a read and never touched by the
user would either revive a deactivated contact by accident or force the handler to compare-and-ignore.

#### Scenario: Deactivating a contact

- **WHEN** the active endpoint is called with `IsActive = false` for an active contact
- **THEN** the contact becomes inactive and the response carries the whole contact

#### Scenario: Reactivating a contact

- **WHEN** the active endpoint is called with `IsActive = true` for an inactive contact
- **THEN** the contact becomes active and the response carries the whole contact

#### Scenario: Setting the same activeness is a no-op

- **WHEN** the active endpoint is called with `IsActive = true` for a contact that is already active
- **THEN** the request succeeds and the contact stays active

### Requirement: Every response carrying a full contact carries its references

Any endpoint returning a full contact SHALL return that contact's country and language references as they are
stored — including the endpoints whose own mutation touches no reference. A write that changes a job title still
returns the whole contact, and must return it truthfully.

An empty reference set in a response SHALL mean the contact has no such references, never that they were not
loaded. The two are indistinguishable to a consumer, so the system SHALL NOT produce the second.

A reference SHALL come back with its name alongside its id, so a client is not required to hold the catalogue to
read the response.

#### Scenario: An activeness change returns the references untouched

- **WHEN** a contact referencing languages has its activeness changed
- **THEN** the response carries those language references

#### Scenario: References carry their names

- **WHEN** a contact referencing a country and two languages is read
- **THEN** each reference carries its id and its display name

### Requirement: The contacts list is filtered, paged and counted

The list SHALL accept a name search and filters by activeness, contact type, countries, languages and linked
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

## RENAMED Requirements

- FROM: `### Requirement: The lifecycle moves through its own endpoint`
- TO: `### Requirement: Activeness moves through its own endpoint`
