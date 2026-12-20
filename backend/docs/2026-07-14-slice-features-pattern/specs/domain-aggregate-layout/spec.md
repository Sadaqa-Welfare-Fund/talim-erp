## ADDED Requirements

### Requirement: One folder per aggregate

The system SHALL organize the SRM Domain layer with one folder per aggregate under `Domain/<Aggregate>/` (e.g. `Domain/Partners/`), holding the aggregate root and its construction-input parameter objects at the slice root, with `Enums/`, `Events/`, `Specifications/`, and `ValueObjects/` subfolders for that aggregate's SmartEnums, domain events, specifications, and owned value objects. Namespaces SHALL follow the folders (`Talim.Erp.Srm.Domain.<Aggregate>[.Enums|.Events|.Specifications|.ValueObjects]`), keeping the `Talim.Erp.Srm.Domain` root. Types SHALL NOT be bucketed by technical kind at the Domain root (no shared `Domain/Aggregates`, `Domain/Enums`, `Domain/ValueObjects`, `Domain/Events`, `Domain/Specifications`).

#### Scenario: Aggregate types grouped by aggregate

- **WHEN** the Partner aggregate's domain types are inspected
- **THEN** `Partner` and `PartnerProfile` reside at the `Domain/Partners/` slice root, its SmartEnums under `Domain/Partners/Enums/`, `PartnerCreatedDomainEvent` under `Domain/Partners/Events/`, `PartnersListSpecification` under `Domain/Partners/Specifications/`, and `BankAccount` under `Domain/Partners/ValueObjects/`, each with a namespace matching its folder

#### Scenario: New aggregate follows the same layout

- **WHEN** a new SRM aggregate is introduced (e.g. Contact)
- **THEN** it is created under its own `Domain/<Aggregate>/` folder with the same `Enums/`, `Events/`, `Specifications/`, `ValueObjects/` subfolder convention, rather than adding types to a technical-kind bucket

### Requirement: Construction-input objects live with their aggregate but are not aggregates

The system SHALL place an aggregate's construction-input parameter object (e.g. `PartnerProfile`) in the aggregate's folder, and SHALL NOT treat it as an aggregate root or entity: it carries no identity and is not persisted, serving only as the factory input described by the `aggregate-construction` capability.

#### Scenario: Parameter object classified correctly

- **WHEN** `PartnerProfile` is inspected
- **THEN** it lives under `Domain/Partners/` alongside `Partner`, is documented as a non-persisted construction input, and does not implement an aggregate-root or entity marker

### Requirement: Layout convention is documented

The system SHALL document the one-folder-per-aggregate convention in `backend/AGENTS.md` so future aggregate work follows it.

#### Scenario: Convention discoverable in AGENTS.md

- **WHEN** a contributor reads `backend/AGENTS.md`
- **THEN** it states that each SRM domain aggregate lives in its own `Domain/<Aggregate>/` folder with `Enums/`, `Events/`, `Specifications/` subfolders and folder-following namespaces
