## MODIFIED Requirements

### Requirement: Contacts are searchable and filterable by their own attributes

The list SHALL support filtering by a name search and by activeness, contact type and linked partner. The name
search SHALL be case-insensitive and match a substring of the contact's name. The activeness filter SHALL be an
optional boolean (`isActive`): when supplied it narrows to contacts whose `IsActive` flag equals it; when absent
the result is not narrowed by activeness.

The search SHALL be expressed without naming any persistence or provider type, so the domain layer keeps no
infrastructure dependency — a constraint enforced by the architecture fitness tests.

#### Scenario: Name search is case-insensitive

- **WHEN** the list is searched with a term differing in case from a contact's name
- **THEN** that contact is in the result

#### Scenario: Filtering by activeness

- **WHEN** the list is filtered by `isActive = true`
- **THEN** the result contains only active contacts

#### Scenario: Filtering by inactive contacts

- **WHEN** the list is filtered by `isActive = false`
- **THEN** the result contains only inactive contacts

#### Scenario: Filtering by linked partner

- **WHEN** the list is filtered by a partner id
- **THEN** the result contains only contacts linked to that partner

#### Scenario: Absent filters are not applied

- **WHEN** the list is requested with no filters
- **THEN** the result is not narrowed by activeness, contact type, partner, country or language
