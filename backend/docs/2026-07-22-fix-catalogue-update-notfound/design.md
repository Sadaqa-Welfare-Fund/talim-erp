## Context

The SRM API returns typed result unions from FastEndpoints handlers, e.g.
`Results<Ok<CountryResponse>, ValidationProblem, ProblemHttpResult>`. Because the return type is a
closed union rather than a `Task`, each endpoint hand-rolls a `switch` over `result.Status` to pick
the branch. The catalogue `Update` endpoints were written from the same copied skeleton and all
carry the same three arms:

```
ResultStatus.Ok      => TypedResults.Ok(...)
ResultStatus.Invalid => result.ToValidationProblem()
_                    => result.ToProblem()
```

`ArdalisResultHttpExtensions.ToProblem<T>(result)` with no status argument is hardcoded to
`Status500InternalServerError` (`backend/Shared/Talim.Erp.Web/ArdalisResultHttpExtensions.cs:36-37`),
so `NotFound` lands on the `_` arm and answers 500. All eight `Update*CommandHandler` files return
`Result<T>.NotFound()` on an unknown id, and the sibling `Get*Endpoint` files all carry the missing
arm already, so the catalogue read path is correct and only the write path is wrong.

The shared library already owns a correct status map in `ExecuteFailureAsync`
(`ArdalisResultHttpExtensions.cs:62-70`), but it writes to `HttpContext` and returns `Task`, which
does not fit the typed-union signature. It is used only by Notifications endpoints, which return
`Task`. So the repo carries two error conventions, and the one SRM uses has no map.

## Goals / Non-Goals

**Goals:**

- Catalogue update of an unknown id answers 404, matching the eight existing capability specs.
- The catalogue endpoints read as one pattern, so the next copied skeleton carries the fix forward.
- Regression coverage that fails if the arm is dropped again.

**Non-Goals:**

- Changing the parameterless `ToProblem` overload to consult `ResultStatus`. It is the better fix and
  it is one file, but it changes shared behaviour for ApiGateway and Notifications and needs its own
  blast-radius review. Tracked as a follow-up change, not bundled here.
- Converging SRM onto `ExecuteFailureAsync` or otherwise abandoning typed result unions.
- Touching non-catalogue endpoints. Campaign, Project, Contact and Partner endpoints already map
  `NotFound` correctly.

## Decisions

**Add the arm per endpoint rather than fixing the shared default.**
Alternatives considered:

| Option | Files | Fixes | Risk |
|---|---|---|---|
| Add `NotFound` arm to the 8 endpoints | 8 in SRM | The reported bug, fully | None outside SRM |
| Add `NotFound` + `Conflict` arms | 8 in SRM | Also a case no catalogue handler produces | Dead arms |
| Make parameterless `ToProblem` map the status | 1 shared | Every endpoint in the repo at once | Shared-library semantics change across 3 services |

Chosen: the first. The catalogue handlers return only `NotFound` and `Invalid` (verified across all
eight `Update*CommandHandler` files), so an explicit `NotFound` arm closes the gap completely for
this capability with zero reach outside SRM. A `Conflict` arm would be dead code today. The shared
fix stays available and is strictly better long term, but shipping it inside a PR-review bug fix
would mean an unreviewed behaviour change in ApiGateway and Notifications riding on a catalogue
ticket.

**Place the arm second, before `_`, matching `Get*Endpoint`.**
The sibling read endpoints order arms `Ok`, `NotFound`, `Invalid`, `_`. Using the same order makes
the read and write endpoints diffable by eye, which is how the missing arm was spotted in review.

**Guard it with a source-level fitness test, because there is no HTTP harness for SRM.**
A handler test would pass today and prove nothing — the handlers already return `NotFound`. The
defect lives in the endpoint's status-to-HTTP translation, so the assertion belongs above the
handler. But SRM has no endpoint/WebApplicationFactory test project (`tests/` holds only
`Srm.Application.UnitTests`, `Srm.Domain.UnitTests`, `Srm.Infrastructure.IntegrationTests`), and
standing one up is a far bigger change than the bug it would cover.

`Talim.Erp.Architecture.Tests` already exists for exactly this shape of rule — its own summary calls
its tests "fitness functions that turn the golden rules in AGENTS.md into deterministic, fast-failing
tests" — and already references `Talim.Erp.Srm.csproj`. The guard is therefore a source-scan test
there: for each `Api/Endpoints/Catalogues/**/*Endpoint.cs` whose route is id-addressed, assert the
file contains a `ResultStatus.NotFound` arm. NetArchTest inspects IL and cannot see switch arms, so
this reads the `.cs` files directly, locating the repo root by walking up from
`AppContext.BaseDirectory`.

Trade-off accepted: a source scan is coarser than an HTTP assertion — it proves the arm is present,
not that the wire status is 404. It catches the regression that actually happened (a copied skeleton
missing an arm) at near-zero cost. If an SRM endpoint test project lands later, the scenarios in the
spec delta become real HTTP assertions and this test can retire.

## Risks / Trade-offs

- **A client currently treats 500 as retryable and 404 as fatal** → Behaviour change is the point:
  retrying a PUT against an id that does not exist can never succeed. The frontend has no catalogue
  update screen wired to this yet, so there is no known consumer to migrate.
- **The same skeleton gets copied into a ninth catalogue and loses the arm again** → The spec delta
  states the mapping as a uniform requirement across catalogues, and the API tests assert it per
  route, so a new catalogue without the arm fails a test rather than shipping quietly.
- **Eight near-identical edits invite a copy-paste slip on the mapper or response type** → Each edit
  is a single added line that does not name a type; the compiler catches a wrong `result` reference,
  and the per-route tests catch a wrong status.
- **Leaving `_ => ToProblem()` in place keeps the 500 default one arm away from the next gap** →
  Accepted for this change, and the reason the follow-up change is called out in the proposal rather
  than left implicit.

## Migration Plan

No data migration, no contract change, no deployment ordering. The change is additive within one
service and is reverted by dropping the eight lines.

## Open Questions

- Does the follow-up shared-library change (`ToProblem` maps `ResultStatus`) get raised now as a
  separate OpenSpec change, or after this PR merges? It needs a sweep of ApiGateway and Notifications
  callers before it can be scoped.
