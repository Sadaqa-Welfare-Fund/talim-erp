## MODIFIED Requirements

### Requirement: Creating contacts

`POST /api/contacts` SHALL accept a list of contacts and create all of them or none. A request carrying one
behaves identically to a request carrying twenty.

A contact SHALL require a name, an email and a phone number. Contact type, preferred channel, country, city,
job title and languages SHALL be optional. A city SHALL require its country; a country without a city is valid.

A submission SHALL carry at least one and at most 50 contacts. No email address SHALL appear twice in one
submission, compared case-insensitively.

Validation failures SHALL be addressed to the position of the entry that caused them — `Contacts[2].Email`, not
`Email`. The response SHALL carry every contact created, in submitted order, and its `Location` SHALL name the
collection rather than any one contact.

#### Scenario: Several contacts in one request

- **WHEN** an authorized user posts three valid contacts
- **THEN** all three are created in submitted order and returned in the response

#### Scenario: One invalid entry among several

- **WHEN** an authorized user posts three contacts and the second carries an invalid email
- **THEN** no contact is created, and the error names `Contacts[1].Email`

#### Scenario: A contact with only its required fields

- **WHEN** an authorized user posts a contact carrying only a name, an email and a phone
- **THEN** the contact is created, with no contact type, preferred channel, country or city

#### Scenario: A city without a country

- **WHEN** an authorized user posts a contact carrying a city and no country
- **THEN** the request is rejected

#### Scenario: An empty or missing list

- **WHEN** an authorized user posts a request whose `contacts` is absent or empty
- **THEN** the request is rejected with exactly one message

### Requirement: Updating a contact

The update SHALL be a full replace. The preferred channel SHALL be optional, and an omitted channel SHALL clear
a stored preference rather than being rejected or defaulted.

This reverses the previous requirement, which made the channel mandatory on edit precisely so that an omission
could not silently reset a preference. The reversal is deliberate: the channel is now optional at creation, and
a contact that never had one could not otherwise be edited at all.

#### Scenario: An update omits the preferred channel

- **WHEN** a contact with a stored preferred channel is updated without one
- **THEN** the contact's preferred channel is cleared

## REMOVED Requirements

### Requirement: Preferred channel defaults to Email

Removed. A contact may have no preferred channel, and defaulting one would assert a preference nobody stated.

### Requirement: A missing preferred channel is rejected

Removed. Superseded by the update requirement above.
