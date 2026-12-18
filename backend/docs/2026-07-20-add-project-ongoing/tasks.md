## 1. Domain

- [x] 1.1 `ProjectPeriod`: `EndDate` → `DateTimeOffset?`; `Create`/`TryCreate` accept a null end; invariant becomes `end is null || start <= end` (only a present end before the start fails). Update the equality components + doc.

## 2. Application

- [x] 2.1 `CreateProjectCommand`/validator: `EndDate` optional (`NotNull` removed); the `ProjectPeriod.TryCreate` rule runs only when both dates present; start still required.
- [x] 2.2 `UpdateProjectCommand` — no period fields today (edit does not touch the period), so no change unless the edit later opens the period; confirm and note.
- [x] 2.3 `CreateProjectCommandHandler`: build the period with the optional end (`ProjectPeriod.Create(start, end?)`); the code still uses `start.Year`.
- [x] 2.4 `ProjectsListSpecification`: the `from` predicate becomes `p.Period.EndDate == null || p.Period.EndDate >= from` (ongoing is open-ended); `to` unchanged.

## 3. Infrastructure

- [x] 3.1 `ProjectConfiguration`: drop `IsRequired()` on the `EndDate` owned property (nullable column); keep `Navigation(p => p.Period).IsRequired()` and the start index.
- [x] 3.2 Regenerate the migration so `EndDate` is nullable (dev DB recreated).

## 4. Api / Contracts / DTOs

- [x] 4.1 `CreateProjectRequest.EndDate` stays `DateTimeOffset?` (already optional in shape) — confirm the handler/command no longer require it.
- [x] 4.2 `ProjectDto`/`ProjectListItemDto`/`ProjectResponse`/`ProjectListItemResponse`: `EndDate` → `DateTimeOffset?`.
- [x] 4.3 `ProjectMappers`: map the nullable end through.

## 5. Tests

- [x] 5.1 Domain: `ProjectPeriod` allows a null end; `start <= end` enforced only when both present.
- [x] 5.2 Application: create with no end succeeds (ongoing); create with end < start rejected; the list `from` filter includes an ongoing project.

## 6. Verify

- [x] 6.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors.
- [x] 6.2 `dotnet test` — SRM domain + application unit + architecture green (integration where Docker is available).
