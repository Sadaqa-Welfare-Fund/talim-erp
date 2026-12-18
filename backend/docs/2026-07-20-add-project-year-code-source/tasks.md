## 1. Domain

- [x] 1.1 `Project`: add stored `int Year`. Add a `MinProjectYear` const (`2025`). The factory takes `year`, guards `year >= MinProjectYear` (a floor invariant, no clock), and stores it. No domain event.

## 2. Application

- [x] 2.1 `CreateProjectCommand`: add `int Year`.
- [x] 2.2 `CreateProjectCommandValidator`: add `Year` in `[2025, currentYear + 10]` — floor `2025`, ceiling `currentYear + MaxProjectYearsAhead` (const `10`), injecting `TimeProvider` for the current year.
- [x] 2.3 `CreateProjectCommandHandler`: compose the code with `request.Year` (drop `period.StartDate.Year`); pass `request.Year` into `Project.Create`.
- [x] 2.4 `ProjectDto` / `ProjectListItemDto`: add `int Year`; `ProjectMappers` maps `p.Year`.

## 3. Api / Contracts

- [x] 3.1 `CreateProjectRequest`: add `int Year`.
- [x] 3.2 `ProjectResponse` / `ProjectListItemResponse`: add `int Year`.

## 4. Infrastructure

- [x] 4.1 `ProjectConfiguration`: map a required `Year` column.
- [x] 4.2 Regenerate the migration (dev DB recreated — no backfill).

## 5. Tests

- [x] 5.1 Domain: `Year` is stored; the factory rejects a year below `2025`.
- [x] 5.2 Application: validator floor (`< 2025` fails) and ceiling (`> currentYear + 10` fails, using a fixed `TimeProvider`); the handler composes the code from `Year` (a project whose `Year` differs from its start year gets `Year` in the code); mapper exposes `year`.

## 6. Verify

- [x] 6.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors.
- [x] 6.2 `dotnet test` — SRM domain + application unit + architecture green (integration where Docker is available).
