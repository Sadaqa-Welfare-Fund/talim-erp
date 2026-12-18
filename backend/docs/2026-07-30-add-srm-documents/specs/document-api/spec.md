## ADDED Requirements

### Requirement: Upload a document

The system SHALL allow an authorized user to upload a document, requiring `srm:documents.manage`. The request
SHALL be multipart and SHALL carry exactly **one** file, a title, a document type id and exactly one owner
reference; it MAY carry a description.

The content type SHALL be determined from the file's leading bytes. The client's declared content type SHALL be
ignored entirely — it is attacker-controlled, and a file stored under a type it does not have is a file served
back under a type it does not have.

Recognised types SHALL be PDF, PNG, JPEG, DOCX, XLSX and CSV. DOCX and XLSX SHALL be recognised by the archive
signature disambiguated by file extension, and any other archive SHALL be refused outright — the signature alone
cannot distinguish an office document from an arbitrary archive. CSV has no signature and SHALL be accepted on
extension plus a check that the leading bytes are valid text free of control characters; this is the honest limit
of sniffing a text format, and it is why documents are never rendered inline.

An unrecognised file SHALL be refused. The request SHALL be bounded in size, and the bound SHALL NOT exceed the
gateway's own request ceiling.

The uploader SHALL be taken from the authenticated request, never from the payload. Every referenced id — type
and owner — SHALL be verified to exist before the document is persisted, and an unknown id SHALL be reported as a
validation error naming the offending field.

#### Scenario: Uploading a document against a partner

- **WHEN** an authorized user submits a PDF, a title, a type and a partner id
- **THEN** the system stores the file, persists the document, and returns it with its generated id, its type and
  its owner named

#### Scenario: The declared content type is ignored

- **WHEN** an authorized user submits a PDF declared as `image/png`
- **THEN** the document is stored as a PDF

#### Scenario: A file whose bytes are not recognised is refused

- **WHEN** an authorized user submits a file matching none of the recognised signatures
- **THEN** the system rejects the request and stores nothing

#### Scenario: An archive that is not an office document is refused

- **WHEN** an authorized user submits an archive whose extension is neither `.docx` nor `.xlsx`
- **THEN** the system rejects the request and stores nothing

#### Scenario: No owner reference is rejected

- **WHEN** an authorized user submits a file and a title with no owner reference
- **THEN** the system rejects the request and stores nothing

#### Scenario: More than one owner reference is rejected

- **WHEN** an authorized user submits both a partner id and a project id
- **THEN** the system rejects the request and stores nothing

#### Scenario: An unknown document type is rejected

- **WHEN** an authorized user submits a document type id that does not exist
- **THEN** the system rejects the request with a validation error naming the type, and stores nothing

#### Scenario: A file beyond the size bound is rejected

- **WHEN** an authorized user submits a file larger than the bound
- **THEN** the system rejects the request and stores nothing

#### Scenario: A failed write leaves no stored file behind

- **WHEN** the file is stored but persisting the document then fails
- **THEN** the stored file is deleted and the failure is reported

### Requirement: Download a document's content

The system SHALL serve a document's stored bytes, requiring `srm:documents.read`, addressed by the **document's
identifier** rather than by any storage path. The storage key SHALL never appear in a route, a response or a
client.

The response SHALL carry the content type determined at upload, and SHALL declare `nosniff` so a crafted upload
cannot be interpreted as markup. It SHALL always be served as an attachment — a partner document has no inline
preview case, and forcing download removes the whole class of stored script execution at no cost.

Because a document's bytes never change, the response SHALL be cacheable by the client, and privately — it was
obtained on an authenticated request.

A document that does not exist, or has been removed, SHALL yield not-found. So SHALL one whose stored bytes are
missing: a record outliving its content is a broken link, not an error to surface as a fault.

#### Scenario: Content is served with the type it was stored under

- **WHEN** an authorized user requests a stored PDF's content
- **THEN** the bytes are returned as `application/pdf`, marked no-sniff, as an attachment, privately cacheable

#### Scenario: A removed document's content is not served

- **WHEN** an authorized user requests the content of a removed document
- **THEN** the system returns not-found

#### Scenario: A record whose bytes are gone reads as not-found

- **WHEN** the stored file for an existing document is missing
- **THEN** the system returns not-found rather than failing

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

#### Scenario: Reading a partner's documents

- **WHEN** an authorized user lists documents filtered to a partner
- **THEN** that partner's documents are returned, newest first, each carrying its named references

#### Scenario: Filtering by who uploaded

- **WHEN** an authorized user lists documents filtered to an uploader
- **THEN** only documents that user uploaded are returned

#### Scenario: The owner filter widens across ids

- **WHEN** the list is filtered by two partner ids
- **THEN** documents owned by either partner are returned, and the result is not empty

#### Scenario: The storage key is never exposed

- **WHEN** an authorized user lists documents
- **THEN** no row carries the storage key

### Requirement: Edit a document's metadata

The system SHALL allow an authorized user to replace a document's title, description and type, requiring
`srm:documents.manage`. The file, its metadata and the owner SHALL NOT be changeable through this operation.

#### Scenario: Successful edit

- **WHEN** an authorized user replaces a document's title, description and type
- **THEN** the new values are persisted and the file metadata is unchanged

#### Scenario: Editing a document that does not exist

- **WHEN** an authorized user attempts to edit an unknown document id
- **THEN** the system returns not-found

### Requirement: Remove a document

The system SHALL allow an authorized user to remove a document, requiring `srm:documents.manage`. The document
SHALL leave every read and its stored bytes SHALL be deleted once the removal has committed.

#### Scenario: A removed document is gone from the list

- **WHEN** an authorized user removes a document and then lists documents
- **THEN** it is absent

#### Scenario: Removing a document that does not exist

- **WHEN** an authorized user attempts to remove an unknown document id
- **THEN** the system returns not-found

### Requirement: Document endpoints are permission-gated

Reads SHALL require `srm:documents.read` and writes SHALL require `srm:documents.manage`. The download endpoint
SHALL be gated on its own rather than trusting any upstream hop, because the gateway is publicly reachable.

Authorization SHALL be by permission on the documents capability, not by the unguessability of any identifier.

#### Scenario: An unauthenticated request is refused

- **WHEN** a request reaches any document endpoint without authentication
- **THEN** it is refused

#### Scenario: Read permission does not grant writing

- **WHEN** a user holding only `srm:documents.read` attempts an upload
- **THEN** the request is refused
