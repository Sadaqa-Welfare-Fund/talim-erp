## ADDED Requirements

### Requirement: A catalogue endpoint maps a failed result to its conventional HTTP status

The system SHALL map a failed `Result` returned by a catalogue command or query handler to the
conventional HTTP status for that `ResultStatus`, and SHALL NOT report a client-caused failure as a
server error. The per-catalogue specs state that a write against an unknown id returns a not-found
result, but they do not pin the transport status, so an endpoint can satisfy the wording while
answering 500. `NotFound` SHALL become `404 Not Found` and `Invalid` SHALL become `400 Bad Request`
with an RFC7807 validation problem body. A status the endpoint does not recognise SHALL remain
`500 Internal Server Error`, since an unmapped status means the endpoint does not know what happened.

This requirement is uniform across every catalogue — Countries, Currencies, Languages, ProgramAreas,
PartnerTypes, ProjectTypes, CampaignTypes and RedFlags — and across every verb, so a client can
handle catalogue errors without knowing which catalogue it is talking to.

#### Scenario: Updating an unknown catalogue row is not a server error

- **WHEN** an authorized user sends a full-replace update to any catalogue route with an id that does
  not exist
- **THEN** the response status is `404 Not Found` with an RFC7807 problem body, and no response in
  the 5xx range is produced

#### Scenario: A rejected update stays a client error

- **WHEN** an authorized user updates a catalogue row to a name or code already held by another row
- **THEN** the response status is `400 Bad Request` carrying the validation errors, unchanged by this
  requirement

#### Scenario: The same mapping holds for reads and writes

- **WHEN** a catalogue read and a catalogue write both fail on an unknown id
- **THEN** both answer `404 Not Found`, so the status does not depend on the verb used

#### Scenario: An unrecognised failure is still reported as a server fault

- **WHEN** a catalogue handler returns a failed result whose status the endpoint does not map
- **THEN** the response status is `500 Internal Server Error`, so an unhandled failure stays visible
  rather than being flattened into a plausible-looking client error
