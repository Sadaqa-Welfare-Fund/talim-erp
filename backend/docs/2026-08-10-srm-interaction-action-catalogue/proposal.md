## Why

`GET /api/interactions` filters by `action`, and a client has no way to know what to send. The action codes are a
closed vocabulary the logs write — around thirty of them, `Created`, `ProfileUpdated`, `AssessmentRatingRetracted`
— and nothing exposes the list.

That leaves a UI three bad options: a free-text box where a user types `ProfileUpdated` by hand, a hardcoded list
in the frontend that drifts the first time a module adds an action, or no action filter at all. The second is the
one this codebase has explicitly ruled out elsewhere — `partner-audit-trail` requires activity labels to be
*derived, not mapped*, precisely so a new action needs no client release.

This adds the read that makes the filter honest: ask the logs which actions they actually hold.

## What Changes

- A new query returns the **distinct action codes present in the activity logs**, sorted, each with the entity
  types that use it.
- A new endpoint `GET /api/interactions/actions`, gated by the same `srm:interactions.read` as the feed.
- The codes come from the **data**, not from a list maintained beside it. An action a module starts recording
  appears here on its next write, with no change to this code — which is the whole reason for reading rather
  than declaring.
- Grouping by entity type is what lets a client narrow the list to the types it is already filtering by:
  `Approved` belongs to partners and projects, `Blocked` only to tasks, and a task-only feed offering `Approved`
  would advertise a filter that returns nothing.
- The read accepts no filters of its own. It describes the vocabulary, not the feed — an action recorded once a
  year is still a legal filter value, and hiding it behind a date window would make the control's contents depend
  on a filter the caller has not applied yet.

Not in scope: any change to the feed itself, and any caching. The distinct scan is cheap on tables this size and
adding a cache before there is evidence of a problem would be optimising a query nobody has measured.

## Capabilities

### New Capabilities

- `interaction-action-catalogue`: what the vocabulary read returns, where its values come from, how the entity
  types are attached, and the permission that gates it.

### Modified Capabilities

None. `interaction-feed` describes the feed and its filters; this adds a sibling read that tells a client what
one of those filters accepts, without changing the feed's own contract.

## Impact

**Application** (`Services/Talim.Erp.Srm/Application/`)
- `Features/Interactions/Queries/GetInteractionActions/` — query and handler
- `DTOs/InteractionActionDto` — the code and the entity types recording it

**Application contracts + Infrastructure**
- The five activity-log repositories gain a distinct-actions method, each running the `DISTINCT` in the database
  as a direct EF projection — the `GetCriterionAveragesAsync` precedent, and the only shape available:
  `Ardalis.Specification` 9.3.1 offers no `Distinct()`, and its in-memory `PostProcessingAction` would materialise
  every row to deduplicate a few dozen strings

**Api** (`Services/Talim.Erp.Srm/Api/Endpoints/Interactions/`)
- `GetInteractionActionsEndpoint`, gated by `SrmPermissions.Interactions.Read`

**Contracts** (`Shared/Talim.Erp.ApiContracts/Srm/`)
- `InteractionApiRoutes.Actions`
- `InteractionActionResponse`

**Tests**
- Application unit tests: the codes are merged across logs, deduplicated, sorted, and each carries every type
  that records it
- Integration tests: the distinct read returns what the logs hold, and nothing for an empty log

**Unaffected**: no migration, no new permission, no change to the feed endpoint, no frontend.
