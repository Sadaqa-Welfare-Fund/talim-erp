## ADDED Requirements

### Requirement: Compliance is a separate write surface from the profile

A Partner's **assessment** — the organisation's view of the partner — SHALL be written through
`PUT /api/partners/{id}/compliance` and SHALL NOT be writable through `PUT /api/partners/{id}`. The assessment
comprises exactly: risk level, recommendation summary, red-flag references, program-area judgements, and
due-diligence status.

A Partner's **profile** — what the partner is — SHALL be written through `PUT /api/partners/{id}` and SHALL NOT
be writable through `/compliance`. Neither endpoint SHALL alter any field the other owns, including as a
side effect of replacing its own.

Both endpoints SHALL require the same permission (`srm:partners.manage`). The split is about what a payload
coherently means, not about who may write it.

#### Scenario: Updating the profile leaves the assessment standing

- **WHEN** a partner carrying a risk level, red flags and judgements has its profile updated
- **THEN** the profile becomes exactly the supplied values and every assessment field is retained unchanged

#### Scenario: Updating the compliance leaves the profile standing

- **WHEN** a partner has its compliance updated
- **THEN** the assessment becomes exactly the supplied values and the name, contact details, address, partner
  type, countries, languages, served program areas and bank accounts are retained unchanged

#### Scenario: The profile endpoint does not accept assessment fields

- **WHEN** a client updates a partner's profile
- **THEN** the request carries no risk level, recommendation summary, red-flag ids or program-area judgements

#### Scenario: Partner type is profile, risk level is assessment

- **WHEN** a partner's compliance is updated
- **THEN** its partner type is unchanged — the two are set independently, and neither endpoint restates the
  other's value to write its own

### Requirement: Compliance replaces the assessment in full

`PUT /api/partners/{id}/compliance` SHALL replace each assessment field in full: the supplied value becomes the
partner's complete value for that field. Omitted collections SHALL be cleared, not retained. Omitting the
recommendation summary SHALL clear it.

The due-diligence status SHALL be **required**. Every other field defaults when omitted, but due diligence is a
process someone worked through rather than an opinion someone holds: defaulting an omitted status to
`NotStarted` would let a save that forgot the field silently undo that work and announce a regression nobody
performed. A request without it SHALL be rejected with a validation error.

Replacing the program-area judgements SHALL NOT affect the partner's served program areas, which are profile.

#### Scenario: Supplied red flags replace the existing set

- **WHEN** a partner carrying red flags A and B has its compliance updated with only red flag B
- **THEN** the partner carries exactly red flag B

#### Scenario: Omitting the red flags clears them

- **WHEN** a partner carrying red flags has its compliance updated without any red-flag ids
- **THEN** the partner has no red-flag references

#### Scenario: Omitting the judgements clears them without touching the claim

- **WHEN** a partner that serves a program area and is judged `RecommendedFor` it has its compliance updated
  with no judgements
- **THEN** the partner has no judgements and still serves the program area

#### Scenario: Unknown assessment catalogue ids rejected

- **WHEN** a compliance update references a program-area id or a red-flag id that does not exist
- **THEN** the system rejects the request with a validation error and persists nothing

#### Scenario: A compliance update without a due-diligence status is rejected

- **WHEN** a compliance update omits the due-diligence status
- **THEN** the system rejects the request with a validation error and persists nothing — no field is written,
  including the ones that were supplied

### Requirement: A partner always carries a risk level

`RiskLevel` SHALL always have a value. A partner created without one SHALL be `Low`, and a compliance update
that omits it SHALL set it to `Low` rather than clear it. There is no "not assessed" risk level: an unreviewed
partner and a partner reviewed and found low-risk are the same state.

#### Scenario: A partner is created without a risk level

- **WHEN** a partner is created and no risk level is supplied
- **THEN** the partner's risk level is `Low`

#### Scenario: A compliance update omits the risk level

- **WHEN** a partner whose risk level is `High` has its compliance updated without a risk level
- **THEN** the partner's risk level is `Low`

#### Scenario: Reading a partner always exposes a risk level

- **WHEN** any partner is read
- **THEN** the response carries a risk level — the field is never absent or null

### Requirement: Due-diligence status is part of the assessment

The due-diligence status SHALL be set through `/compliance` and SHALL NOT have an endpoint of its own. It SHALL
default to `NotStarted` on creation, SHALL NOT be settable at creation, and SHALL be required on every
compliance update.

Setting the status to a value it already holds SHALL raise no domain event: the event announces a change, and
restating a value is not one. Setting it to a different value SHALL raise `PartnerDueDiligenceChanged`.

#### Scenario: Due diligence moves

- **WHEN** a partner whose due diligence is `NotStarted` has its compliance updated with `InProgress`
- **THEN** the status becomes `InProgress` and a due-diligence-changed event is raised

#### Scenario: Restating the due-diligence status raises nothing

- **WHEN** a partner whose due diligence is `InProgress` has its compliance updated with `InProgress`
- **THEN** the status stays `InProgress` and no due-diligence-changed event is raised

#### Scenario: A compliance save that changes only the risk level

- **WHEN** a compliance update changes the risk level and re-sends the unchanged due-diligence status
- **THEN** no due-diligence-changed event is raised

#### Scenario: Due diligence starts NotStarted

- **WHEN** a partner is created
- **THEN** its due-diligence status is `NotStarted`

### Requirement: Approval and MoU are acts, not assessment fields

Approval and MoU signing SHALL keep their own endpoints (`PUT /api/partners/{id}/approval`,
`POST /api/partners/{id}/mou`) and SHALL NOT be settable through `/compliance` or through any full-replace
payload.

They differ from the assessment in kind: each records an actor and a moment, and MoU signing is irreversible —
the aggregate offers no operation to un-sign. A full-replace field for either would require a meaning for
"absent" that the domain does not have.

#### Scenario: Compliance does not carry the approval

- **WHEN** a partner's compliance is updated
- **THEN** its approval state, approval reason, approver and approval date are unchanged

#### Scenario: Compliance does not carry the MoU

- **WHEN** a partner's compliance is updated
- **THEN** its MoU signed state, signatory and signature date are unchanged

#### Scenario: Compliance does not carry the lifecycle status

- **WHEN** a partner's compliance is updated
- **THEN** its lifecycle status (`Draft`/`Active`/`Suspended`/`Archived`) is unchanged — it moves only through
  its own guarded transitions

### Requirement: Assessment fields are settable at creation

A partner MAY be created with any assessment field, each optional. Omitted fields SHALL take their default:
risk level `Low`, due-diligence status `NotStarted`, recommendation summary absent, red flags and judgements
empty. MoU signed and approved-for-new-projects SHALL be false and SHALL NOT be settable at creation.

This mirrors the lifecycle status, which is chosen at creation and never through the profile update.

#### Scenario: A partner is created with no assessment

- **WHEN** a partner is created with only its required core
- **THEN** its risk level is `Low`, its due diligence is `NotStarted`, it has no recommendation summary, no red
  flags and no judgements, its MoU is unsigned and it is not approved for new projects

#### Scenario: A partner is created with an assessment

- **WHEN** a partner is created with a risk level, red flags and judgements
- **THEN** the partner carries them, and its due diligence is still `NotStarted`
