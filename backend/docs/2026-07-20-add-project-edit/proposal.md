## Why

`add-project-core` shipped Project as create + read + a guarded state machine, deliberately with **no edit** —
full-replace edit was deferred to V2 (`add-project-edit`) because arbitrary field edits collide with the computed
project code and the frozen money context. This change lands the **safe half** of that edit now: a full-replace
`PUT` over only the fields that carry no invariant — title, description, region, priority and manager. The
code-feeding references (campaign, country, period, type), the identity (code, sequence), the status machine and
the frozen money context (currency, rate, goals) stay out, so nothing can desynchronise the code or the budget.

## What Changes

- Add a `Project.SetDetails(title, priority, partnerId, region, description, managerUserId, targetQty, beneficiaryCount)`
  aggregate mutator — a single focused full-replace of the editable slice. It touches no identity, status,
  code-feeding reference or frozen money field.
- Add a `PUT /api/projects/{id}` full-replace edit: title (required), priority, **partner**, the **delivery goals**
  (target quantity, beneficiary count), and the optional region, description and manager. The partner id is checked
  to exist. Gated by `srm:projects.manage`, returning the whole project.
- The edit SHALL NOT accept code, sequence, status, campaign/country/type ids, the period, currency or exchange
  rate — those are identity, machine-driven, code-feeding or frozen. Partner is editable (it is **not** in the
  code); the delivery goals are editable (permanent-by-create was a product default, not an invariant).
- Document the two **deferred special-case editors** as future work in the spec: a code-feeding editor
  (campaign/country/type/start-year → decides the code's fate) and a money editor (currency/rate → decides how
  computed money re-bases). Neither is built here.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `project-api`: adds a full-replace edit requirement — the editable detail slice, and the explicit exclusion of
  every identity/machine/code-feeding/frozen field.

## Impact

- **Domain**: `Domain/Projects/Aggregates/Project.cs` — a `SetDetails` mutator.
- **Application**: `Features/Projects/Commands/UpdateProject/` — command (`{ Id, Title, Priority?, PartnerId,
  Region?, Description?, ManagerUserId?, TargetQty?, BeneficiaryCount? }`), handler (load, verify partner exists,
  `SetDetails`, persist, resolve names, return DTO), validator.
- **Api / Contracts**: `UpdateProjectEndpoint` (`PUT`), `UpdateProjectRequest`, `ProjectApiRoutes.Update`.
- **Tests**: aggregate `SetDetails` replaces the slice and leaves code/status/refs/money untouched; validator;
  handler NotFound + happy path.
- No migration (no schema change). No change to the state machine, code generation, or money context.

> **Depends on `add-project-core`** landing first (it introduces the `project-api` capability, the `Project`
> aggregate and the endpoints this extends). Sequence: archive `add-project-core`, then apply this.
