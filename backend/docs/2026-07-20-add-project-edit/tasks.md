## 1. Domain

- [x] 1.1 Add `Project.SetDetails(string title, ProjectPriority priority, Guid partnerId, string? region, string? description, Guid? managerUserId, int? targetQty, int? beneficiaryCount)` — guards `title`/`priority`/`partnerId`, trims text, full-replaces the editable slice (title, priority, partner, goals, region, description, manager). Touches no identity/status/code-feeding/money field. No domain event.

## 2. Application

- [x] 2.1 `UpdateProjectCommand` — `{ Guid Id, string Title, string? Priority, Guid? PartnerId, string? Region, string? Description, Guid? ManagerUserId, int? TargetQty, int? BeneficiaryCount }`, `IRequest<Result<ProjectDto>>, ITransactional`.
- [x] 2.2 Handler: `GetByIdAsync` (`NotFound`); verify partner exists (`Result.Invalid` naming the field); resolve priority (omitted keeps current); call `SetDetails`; `UpdateAsync`; resolve names; return `ProjectDto`.
- [x] 2.3 Validator: title required + max 300; partner required (non-empty Guid); region max 200; description max 2000; priority membership when present; target/beneficiary `>= 0` when present.

## 3. Api & Contracts

- [x] 3.1 `ProjectApiRoutes.Update` = `{Base}/{{id}}` (`PUT`).
- [x] 3.2 `UpdateProjectRequest(string Title, string? Priority, Guid? PartnerId, string? Region, string? Description, Guid? ManagerUserId, int? TargetQty, int? BeneficiaryCount)`.
- [x] 3.3 `UpdateProjectEndpoint` — `PUT /api/projects/{id}`, `Policies(srm:projects.manage)`, maps route id + body, returns `ProjectResponse`.

## 4. Tests

- [x] 4.1 Domain unit: `SetDetails` replaces title/priority/partner/goals/region/description/manager and leaves code, status, sequence, campaign/country/type, period, currency and rate unchanged.
- [x] 4.2 Application unit: validator (title/partner required, priority membership); handler NotFound on unknown id, Invalid on unknown partner, happy path.

## 5. Verify

- [x] 5.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors.
- [~] 5.2 `dotnet test` — SRM domain + application unit + architecture green (integration where Docker is available).
