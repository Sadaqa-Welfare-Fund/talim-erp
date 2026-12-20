## MODIFIED Requirements

### Requirement: A partner always carries a risk level

`RiskLevel` SHALL always have a value, and that value SHALL be derived from the partner's assessment score
rather than supplied. A partner nobody has rated SHALL be `Unassessed`. There is no manual override: no create
or update request accepts a risk level, and no compliance update can set or clear it.

`Unassessed` and `Low` are distinct states. An unreviewed partner and a partner reviewed and found low-risk are
not the same thing, and the field SHALL NOT report the second when it means the first.

The level SHALL be recomputed in the same transaction as the rating that moved the score, and a move between
bands SHALL be recorded in the partner's activity log.

#### Scenario: A partner is created

- **WHEN** a partner is created
- **THEN** its risk level is `Unassessed`

#### Scenario: A compliance update is sent

- **WHEN** a partner has its compliance updated
- **THEN** its risk level is unchanged, whatever the request carries

#### Scenario: A rating moves the partner into another band

- **WHEN** a rating is recorded that moves a partner's assessment score from 3.10 to 2.80
- **THEN** the partner's risk level becomes `High` and an activity-log row records the transition

#### Scenario: A rating leaves the partner in the same band

- **WHEN** a rating is recorded that moves a partner's assessment score from 4.10 to 4.30
- **THEN** the partner's risk level stays `Low` and no transition is logged

#### Scenario: Reading a partner always exposes a risk level

- **WHEN** any partner is read
- **THEN** the response carries a risk level — the field is never absent or null

### Requirement: Assessment fields are settable at creation

A partner MAY be created with any assessment field except the risk level, each optional. Omitted fields SHALL
take their default: due-diligence status `NotStarted`, recommendation summary absent, red flags and judgements
empty. MoU signed and approved-for-new-projects SHALL be false and SHALL NOT be settable at creation.

The risk level SHALL NOT be settable at creation. It is derived from the assessment score and has no default to
choose.

#### Scenario: A partner is created with no assessment

- **WHEN** a partner is created with only its required core
- **THEN** its risk level is `Unassessed`, its due diligence is `NotStarted`, it has no recommendation summary,
  no red flags and no judgements, its MoU is unsigned and it is not approved for new projects

#### Scenario: A partner is created with an assessment

- **WHEN** a partner is created with red flags and judgements
- **THEN** the partner carries them, its due diligence is still `NotStarted`, and its risk level is
  `Unassessed`
