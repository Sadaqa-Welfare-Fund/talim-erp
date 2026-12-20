## ADDED Requirements

### Requirement: Editing a project replaces its editable details

The system SHALL expose a full-replace edit (`PUT /api/projects/{id}`) over a project's **editable detail slice**:
its title (required), priority, the **partner** it is delivered by, the delivery goals (**target quantity** and
**beneficiary count**), and the optional region, description and manager. The supplied values become that slice's
complete state and an omitted optional value clears it. The partner id SHALL be checked to exist (a validation
failure, not a database error) — the same existence rule create applies. The edit SHALL require
`srm:projects.manage` and SHALL return the whole project.

The edit SHALL NOT accept, and SHALL never change, any of:
- the **identity** — `code` and `sequenceInCampaign` (computed once at creation);
- the **status** — it moves only through the guarded transition endpoints, never a field on the edit;
- the **code-feeding references** — campaign, country, project type, and the period (its start year), because the
  project code (`YEAR-TYPE-COUNTRY-NN`) is composed from them and an edit here would desynchronise it. Partner is
  **not** among these — it does not appear in the code, so it is editable;
- the **frozen money context** — currency and exchange rate, frozen at creation so a budget computed against the
  rate stays reproducible.

Partner and the delivery goals are editable because neither feeds the code nor the frozen money base: changing the
delivering partner or a target is a legitimate fact update. Currency/rate and the code-feeding references are the
subject of two deferred special-case editors (see the next requirement).

#### Scenario: Editing the detail slice

- **WHEN** an authorized user edits a project's title, priority, partner, target quantity, beneficiary count,
  region, description and manager
- **THEN** those fields are replaced and the response carries the whole project with the new values

#### Scenario: An unknown partner is a validation failure

- **WHEN** an edit names a partner id that no partner matches
- **THEN** the request is rejected with a validation error naming the field, and nothing is persisted

#### Scenario: Omitted optional value is cleared

- **WHEN** a project with a region is edited by a payload carrying none
- **THEN** the project has no region

#### Scenario: The edit cannot move the status

- **WHEN** an edit is submitted for a project
- **THEN** the project's status is whatever it was, the edit having no field to express one

#### Scenario: The edit cannot change identity, code-feeding references or money

- **WHEN** an edit is submitted for a project
- **THEN** its code, sequence, campaign, country, type, period, currency and exchange rate are unchanged, the edit
  having no field to express them

#### Scenario: Editing a non-existent project

- **WHEN** an edit names a project id that does not exist
- **THEN** the system returns a not-found result

#### Scenario: A missing title is rejected

- **WHEN** an edit omits the title
- **THEN** the request is rejected with a validation error

### Requirement: The code-feeding and money edits are deferred special-case editors

The detail edit SHALL NOT expose a project's **code-feeding references** (campaign, country, project type, and the
period's start year) or its **frozen money context** (currency, exchange rate). Each SHALL be a distinct future
editor with its own rules, deferred by design because each carries an invariant the detail edit must never
silently break:

- A **code-feeding editor** SHALL, when it changes the campaign, country, project type or the start year, decide
  the fate of the computed code (`YEAR-TYPE-COUNTRY-NN`) explicitly — regenerate (and how the sequence and any
  references react), version, or refuse — rather than leave a code that no longer matches its parts. Until that
  editor exists, these fields change only through create.
- A **money editor** SHALL, when it changes the currency or exchange rate, define how already-computed money
  (budgets multiplied against the frozen rate, once cost-breakdown/phases exist) is re-based or preserved, so
  historical figures do not silently shift. Until that editor exists, currency and rate change only through create.

#### Scenario: The detail edit rejects code-feeding and money fields by omission

- **WHEN** the project detail edit is used
- **THEN** it exposes no field for campaign, country, project type, period, currency or exchange rate, so those
  cannot be changed through it

#### Scenario: The special-case editors are documented, not yet built

- **WHEN** a code-feeding or money change is needed today
- **THEN** it is done by recreating the project (or deferred), and the dedicated editor with its full treatment is
  recorded here as future work
