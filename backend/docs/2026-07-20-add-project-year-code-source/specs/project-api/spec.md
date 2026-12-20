## MODIFIED Requirements

### Requirement: Creating a project accepts the core and computes the code

A create SHALL require a title, a project type id, a campaign id, a partner id, a country id, a start date, a
**program `Year`**, a priority, a currency id and an exchange rate. The end date is optional — an omitted end means
the project is ongoing. The `Year` SHALL be validated: at least `2025` and at most `currentYear + 10` (a fixed
horizon). It SHALL accept an optional region, description, manager id, and the optional delivery goals. A create
SHALL NOT accept a status — a project is born Draft.

The referenced type, campaign, partner, country and currency ids SHALL be verified to exist in the handler,
reporting the first that fails as a validation error naming the field. The manager id SHALL NOT be validated for
existence at create — it is a bare user id. When an end date is supplied it SHALL NOT be earlier than the start
date. The code SHALL be generated server-side from the `Year` (its `YEAR` segment), the campaign type, the country
and the sequence — **never from the start year** — and SHALL NOT be accepted from the client. `Year` and the dates
are independent (no rule ties them).

#### Scenario: The code's year comes from the Year field

- **WHEN** a create is posted with a `Year` that differs from the start date's year
- **THEN** the code's `YEAR` segment is the `Year`, and the start year is not used

#### Scenario: A year below the floor is rejected

- **WHEN** a create is posted with a `Year` earlier than 2025
- **THEN** the request is rejected with a validation error and nothing is persisted

#### Scenario: A year beyond the horizon is rejected

- **WHEN** a create is posted with a `Year` later than the current year plus ten
- **THEN** the request is rejected with a validation error and nothing is persisted

#### Scenario: A create is born Draft

- **WHEN** a valid create is posted
- **THEN** the project's status is Draft, the create having no way to express another

### Requirement: The code-feeding and money edits are deferred special-case editors

The detail edit SHALL NOT expose a project's **code-feeding references** (campaign, country, project type, and the
program **`Year`**) or its **frozen money context** (currency, exchange rate). Each SHALL be a distinct future
editor with its own rules, deferred by design because each carries an invariant the detail edit must never silently
break:

- A **code-feeding editor** SHALL, when it changes the campaign, country, project type or the `Year`, decide the
  fate of the computed code (`YEAR-TYPE-COUNTRY-NN`) explicitly — regenerate (and how the sequence and any
  references react), version, or refuse — rather than leave a code that no longer matches its parts. Until that
  editor exists, these fields change only through create.
- A **money editor** SHALL, when it changes the currency or exchange rate, define how already-computed money is
  re-based or preserved. Until that editor exists, currency and rate change only through create.

The **start date is no longer code-feeding** — the code takes its year from the `Year` field, not the start — so
the start date is free to become editable through a following change (it is not part of the deferred code-feeding
set).

#### Scenario: The detail edit rejects code-feeding and money fields by omission

- **WHEN** the project detail edit is used
- **THEN** it exposes no field for campaign, country, project type, `Year`, currency or exchange rate, so those
  cannot be changed through it

#### Scenario: The Year is create-only

- **WHEN** a change to a project's `Year` is needed
- **THEN** it is done by recreating the project (or deferred), the dedicated code-regeneration editor being recorded
  as future work
