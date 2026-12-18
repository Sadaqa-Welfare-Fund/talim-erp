## MODIFIED Requirements

### Requirement: Catalogue membership validated against the database

When a Partner is created or updated, the system SHALL verify that every referenced catalogue id exists
in its catalogue table, rejecting the request with a validation error if any id is unknown.

The check SHALL run in a fixed order — partner type, then countries, then languages, then program areas, then
red flags — and SHALL stop at the first catalogue that fails, reporting that catalogue alone. Each catalogue
SHALL be resolved in a single lookup rather than one lookup per id, and a partner's operating countries and its
address country SHALL be resolved together in that one Countries lookup. Ids that are absent or empty SHALL
be skipped by this check; requiring them is the concern of the per-command stateless validation.

The order is a total order over the catalogues a **single request** carries, not a claim that every request
carries all five. Creating a partner carries all of them. Updating the profile carries partner type, countries
and served program areas; updating the compliance carries judged program areas and red flags. Each request
checks its own ids in the order above, and reports the first of *its* catalogues that fails.

#### Scenario: Unknown catalogue id rejected

- **WHEN** a create or update references a country/language/program-area/red-flag id that does not exist
- **THEN** the system rejects the request with a validation error and persists nothing

#### Scenario: All ids valid

- **WHEN** every referenced id exists in its catalogue table
- **THEN** the system persists the partner with its references

#### Scenario: Only the first failing catalogue reported

- **WHEN** a create or profile update references an unknown country id and an unknown language id in the same request
- **THEN** the system reports the country failure alone and does not report the language failure

#### Scenario: Red flags are checked last

- **WHEN** a create or a compliance update references an unknown program-area id and an unknown red-flag id in the same request
- **THEN** the system reports the program-area failure alone

#### Scenario: Address country failure attributed to the country references

- **WHEN** a create or profile update supplies an address country id that does not exist, and the operating country ids all exist
- **THEN** the system rejects the request with a validation error identified as `CountryIds`

#### Scenario: Each endpoint checks only the catalogues it carries

- **WHEN** a compliance update supplies valid judged program areas and red flags, while the partner already references a country
- **THEN** the check queries program areas and red flags only — countries, languages and partner type are not this request's concern

#### Scenario: Empty ids skipped

- **WHEN** a create or update supplies an empty catalogue id list, or ids that are all empty (`Guid.Empty`)
- **THEN** the existence check queries nothing for that catalogue and raises no error from it

#### Scenario: Skipping an empty id is not accepting it

- **WHEN** the existence check skips an empty id
- **THEN** whether the request succeeds is decided elsewhere — an empty id in a bare id list (countries, languages, red flags) is dropped from the reference set, while an empty id in a program-area reference is rejected as a validation error

#### Scenario: Duplicate ids do not fail the check

- **WHEN** a create or update references the same valid catalogue id more than once
- **THEN** the existence check passes

### Requirement: Updating a partner replaces its catalogue references in full

Updating a partner SHALL replace each catalogue reference set in full — the supplied ids become the
partner's complete set for that relationship. References that were present but are not supplied SHALL be
removed, not retained; supplied references SHALL NOT be appended to the existing ones. Omitting a set
entirely SHALL clear it.

A partner's served program areas and its program-area judgements are **two** such sets, not one: replacing
either leaves the other whole. "In full" is scoped to the set being replaced, never to the join table.

The reference sets are owned by **two** endpoints, and full-replace is scoped to the sets the endpoint being
called owns:

| set | endpoint |
|---|---|
| countries (operating + address), languages, served program areas, partner type | `PUT /api/partners/{id}` |
| program-area judgements, red flags | `PUT /api/partners/{id}/compliance` |

Neither endpoint SHALL clear, replace, or otherwise disturb a set the other owns. A full-replace update that
omits every field it owns clears exactly those sets and leaves the other endpoint's sets untouched.

#### Scenario: Supplied references replace the existing set

- **WHEN** a partner referencing countries A and B is updated with only country B
- **THEN** the partner references exactly country B — A is removed and B is not duplicated

#### Scenario: Omitting a reference set clears it

- **WHEN** a partner with language references is updated without any language ids
- **THEN** the partner has no language references

#### Scenario: Judgements are replaced as a whole, and only the judgements

- **WHEN** a partner judged `RecommendedFor` a program area, and serving that same area, has its compliance updated with `CautionFor` for it
- **THEN** the partner carries exactly one judgement, `CautionFor` — and still serves the area, because a judgement replacement never touches the partner's own claim

#### Scenario: An empty profile update does not clear the red flags

- **WHEN** a partner carrying red flags and judgements has its profile updated with no countries, no languages and no served program areas
- **THEN** its countries, languages and served program areas are cleared, and its red flags and judgements are untouched — they are not this endpoint's sets

#### Scenario: An empty compliance update does not clear the countries

- **WHEN** a partner referencing countries and languages has its compliance updated with no red flags and no judgements
- **THEN** its red flags and judgements are cleared, and its countries and languages are untouched
