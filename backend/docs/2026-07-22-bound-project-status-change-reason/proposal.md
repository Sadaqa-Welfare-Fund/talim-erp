## Why

`ChangeProjectStatusCommandValidator` requires a reason when the target status is Rejected but never
bounds its length. The same `Reason` reaches two columns: the handler routes it to `project.Reject(...)`
→ `RejectionReason` and to `project.Cancel(...)` → `CancellationReason`, both `varchar(1000)`. The
aggregate guards only against null or whitespace (`Project.cs:208`) or normalises it (`Project.cs:237`),
so a long reason passes every check above the database and fails at `UPDATE` with `22001`, surfacing as
an unhandled 500.

This is the fourth instance of the same class in this PR and, on measurement, the last one. Every other
capped string column in SRM is already covered: Project's title, region, description and pause reason;
Campaign's name and description; and Contact's and Partner's fields, closed in
`bound-contact-partner-string-lengths`. `Project.Code` has no rule by design — it is generated from a
sequence server-side and never accepted from a request.

`stored-value-bounds`, published earlier in this same PR, already requires this. What is missing is not
a decision but its application.

## What Changes

- `Project` declares `public const int MaxReasonLength = 1000`, the value its three reason columns
  already carry.
- `ProjectConfiguration` maps `PauseReason`, `RejectionReason` and `CancellationReason` through that
  constant instead of repeating the literal.
- `ChangeProjectStatusCommandValidator` bounds `Reason` by it. The rule carries no `When` on the target
  status: `Cancel` accepts an optional reason and still stores it, so the bound applies on both paths,
  and `MaximumLength` passes a null value on its own.
- `SetProjectPauseCommandValidator` reads the constant in place of its literal `1000`, so the three
  reasons agree by construction rather than by coincidence.
- Cover the boundary: at 1000 accepted, at 1001 rejected, for both the Rejected and the Cancelled path.

Deliberately excluded: the remaining duplicated literals elsewhere in the SRM configurations and
validators — Project's title, region and description, Campaign's name and description, Contact's name,
job title and city, Partner's name, recommendation summary and approval reason. Every one of them is
already bounded correctly on both sides; the number is merely typed twice. That is drift risk without a
bug, and it is cleanup rather than a review fix.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `stored-value-bounds`: the requirement that every persisted string on a write surface is bounded
  already exists and already covers this case in principle. Its scenario list names contact and partner
  details only, so a status-change reason is added — the scenarios are the testable surface, and a case
  that is covered by the prose but by no scenario is a case nobody checks.

## Impact

- `Services/Talim.Erp.Srm/Domain/Projects/Aggregates/Project.cs` — one constant.
- `Infrastructure/Persistence/Configurations/ProjectConfiguration.cs` — three literals become the
  constant.
- `Application/Features/Projects/Commands/ChangeProjectStatus/ChangeProjectStatusCommandValidator.cs` —
  one added rule.
- `Application/Features/Projects/Commands/SetProjectPause/SetProjectPauseCommandValidator.cs` — literal
  becomes the constant.
- API behaviour: rejecting or cancelling a project with a reason longer than 1000 characters changes
  from `500` to a `400` validation problem. Nothing that previously succeeded starts failing — the
  rejected range was never storable.
- No migration: the constant equals the value the columns already carry. To be verified, not assumed.
