## MODIFIED Requirements

### Requirement: Read documents

The system SHALL return a paged list of documents, requiring `srm:documents.read`, newest first. Each row SHALL
carry the document whole — its title, description, type as `{ id, name }`, whichever owner reference is set as
`{ id, name }`, its file metadata, its uploader as `{ id, name }`, and its audit metadata. It SHALL NOT carry the
storage key.

The list SHALL accept optional filters: free text over title and description; document type ids; partner,
campaign, project, contact and task ids; uploader ids; and an upload-date window. The response SHALL carry page
number, page size, total count and total pages, and the total SHALL reflect the same filters as the page.

Every multi-value filter SHALL widen across the ids supplied — documents matching **any** of them — because each
is a single-valued column, so a conjunction would be unsatisfiable and would empty every multi-value page.

The five owner filters SHALL widen the same way **across kinds**, not only within one. A document names exactly
one owner, so requiring a partner id **and** a project id asks for a row with two owners, which the aggregate
forbids on every row — a conjunction there is unsatisfiable by construction and returns nothing for any data.
Naming more than one owner kind SHALL therefore return the documents matching **any** of the kinds named. The
widening SHALL cover only the owner filters that carry ids; an owner kind the caller did not name SHALL neither
widen nor restrict the result.

Every other filter SHALL continue to narrow: document type, uploader and the upload-date window SHALL each
restrict the result further, and SHALL restrict the owner group as a whole rather than joining it. Mutual
exclusivity is what makes a conjunction meaningless, and it holds only among the owner kinds.

#### Scenario: Reading a partner's documents

- **WHEN** an authorized user lists documents filtered to a partner
- **THEN** that partner's documents are returned, newest first, each carrying its named references

#### Scenario: Filtering by who uploaded

- **WHEN** an authorized user lists documents filtered to an uploader
- **THEN** only documents that user uploaded are returned

#### Scenario: The owner filter widens across ids

- **WHEN** the list is filtered by two partner ids
- **THEN** documents owned by either partner are returned, and the result is not empty

#### Scenario: The owner filter widens across kinds

- **WHEN** the list is filtered by a partner id and a project id together
- **THEN** the documents owned by that partner and the documents owned by that project are all returned, and the
  result is not empty merely because the two kinds were named together

#### Scenario: Three owner kinds widen the same way

- **WHEN** the list is filtered by a partner id, a contact id and a task id together
- **THEN** the documents owned by any one of the three are returned

#### Scenario: A single owner kind is unchanged

- **WHEN** the list is filtered by one owner kind alone
- **THEN** the result is exactly what that filter returned before owner kinds widened across each other

#### Scenario: An unnamed owner kind does not restrict

- **WHEN** the list is filtered by a partner id and no other owner kind
- **THEN** documents owned by campaigns, projects, contacts and tasks are excluded because they do not match the
  partner filter, not because their own kind was left unnamed

#### Scenario: A non-owner filter still narrows the owner group

- **WHEN** the list is filtered by a partner id, a project id and a document type id
- **THEN** only documents of that type are returned, drawn from those owned by either the partner or the project

#### Scenario: The total counts the widened result

- **WHEN** a list filtered by two owner kinds is requested with a page size smaller than the number of matches
- **THEN** the reported total counts every document matching either kind, and the pages walk exactly that many

#### Scenario: The storage key is never exposed

- **WHEN** an authorized user lists documents
- **THEN** no row carries the storage key
