## MODIFIED Requirements

### Requirement: Create partner

The system SHALL create a partner from a required core — `name`, `partnerType`, a required contact (`email`,
`phone`) and a required `address`. Email and phone MUST be valid; the address MUST carry its core fields
(line 1, city, state, postal code, country). Optional data — `website`, `recommendationSummary`, the
program-area/country/language lists and bank accounts — MAY be omitted. The create request MAY carry a `status`
limited to `Draft` or `Active`, defaulting to `Draft` when omitted; any other status value is rejected. A newly
created partner is not approved for new projects.

The create request SHALL NOT accept a `riskLevel`. The field is derived from the assessment score and a
supplied value has nothing to set. A request still carrying one is not rejected — unknown members are ignored —
but the value has no effect.

#### Scenario: Creation with the required core

- **WHEN** a user with the `srm:partners.manage` permission sends `POST /api/partners` with `name`,
  `partnerType`, `email`, `phone` and a complete `address`
- **THEN** the partner is created with status `Draft` and risk level `Unassessed`

#### Scenario: A legacy client still sends a risk level

- **WHEN** a client written against the previous contract sends `POST /api/partners` with a `riskLevel`
- **THEN** the partner is created, the value is ignored, and its risk level is `Unassessed`
