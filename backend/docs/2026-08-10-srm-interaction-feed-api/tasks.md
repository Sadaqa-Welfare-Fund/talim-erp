## 1. Permission

- [x] 1.1 Add `Interactions.Read` (`srm:interactions.read`) to `SrmPermissions`, documenting beside it that it is an auditing right implied by no resource permission, and why the narrow-first direction was chosen
- [x] 1.2 Declare it in `SrmPermissionManifest` — the only way the reconciler seeds it and `PermissionKeyConsistencyTests` can see it

## 2. Entity-name resolution

- [x] 2.1 Add `IInteractionEntityNameResolver` to `Application/Common/`, taking the page's (entity type, entity id) pairs and returning names; document that it batches one lookup per type present, none for a type absent, and never one per row
- [x] 2.2 Implement it over the five bespoke repositories' existing `ListByIdsAsync`, keyed by `SrmModule`
- [x] 2.3 Decide and document the unresolvable case: the item keeps its type and id and loses only its name, never its place in the feed — the position `ActivityActorNameResolver` takes on an unresolvable stamp
- [x] 2.4 Register it in `SrmModuleExtensions`

## 3. The feed query

- [x] 3.1 `GetInteractionFeedQuery`: page number, page size, and the four optional filters (entity types as `SrmModule`, from, to, actor, action)
- [x] 3.2 `GetInteractionFeedQueryValidator`: the `paged-query-bounds` rules, plus the merge's own depth ceiling — reject a page whose `P × S` fetch would be unreasonable, naming the page number
- [x] 3.3 `InteractionFeedItemDto`: entity type, entity id, entity name, action, description, occurrence time, actor
- [x] 3.4 Handler — dispatch the five cross-parent reads, each asked for the top `pageNumber × pageSize`; skip entirely any type the filter excluded
- [x] 3.5 Handler — merge, sort by occurrence time then row id descending, then apply the global skip and take
- [x] 3.6 Handler — sum the five counts into an exact total
- [x] 3.7 Handler — resolve actor names through the existing `IActivityActorNameResolver` and entity names through the new resolver, both over the merged page only

## 4. API surface

- [x] 4.1 `InteractionApiRoutes` in `Shared/Talim.Erp.ApiContracts/Srm/Constants/`
- [x] 4.2 `InteractionFeedItemResponse` in `Shared/Talim.Erp.ApiContracts/Srm/Responses/`
- [x] 4.3 `GetInteractionFeedEndpoint`, returning `PagedResponse<InteractionFeedItemResponse>`, gated by `PermissionPolicy.For(SrmPermissions.Interactions.Read)`, mapping failures with `ExecuteFailureAsync`
- [x] 4.4 Watch the `Permissions` name collision in `Configure()` — use the using alias or the literal policy string, per AGENTS §3

## 5. Tests — the merge

- [x] 5.1 Items from several logs come back in one feed, ordered newest first
- [x] 5.2 The global page is the global page: rows are taken across logs, not per log — a page whose rows all come from one log is returned correctly
- [x] 5.3 Rows sharing an occurrence time have a stable order, and no row appears on two pages while another appears on none
- [x] 5.4 The total is the sum of the per-log counts and responds to filters
- [x] 5.5 An empty feed returns an empty page with a zero total, not an error

## 6. Tests — filters

- [x] 6.1 `entityTypes` narrows the feed, and an excluded type's log is not read at all
- [x] 6.2 The occurrence window bounds the feed
- [x] 6.3 The actor filter returns that user's rows across every log
- [x] 6.4 The action filter selects by action code
- [x] 6.5 The four combine
- [x] 6.6 Recent non-matching rows do not hide older matching ones

## 7. Tests — names and paging

- [x] 7.1 One name lookup per entity type present; none for a type the page did not return
- [x] 7.2 An item whose entity cannot be resolved keeps its type and id, loses only its name, and stays in the feed
- [x] 7.3 A renamed entity reads under its new name on existing items
- [x] 7.4 A row with no audit stamp is returned with no actor rather than omitted
- [x] 7.5 Out-of-range paging is refused; a page beyond the permitted depth is refused naming the page number

## 8. Tests — permission and integration

- [x] 8.1 A caller without `srm:interactions.read` is denied
- [x] 8.2 A caller holding every per-resource read permission but not this one is still denied
- [x] 8.3 `Talim.Erp.Srm.Infrastructure.IntegrationTests`: the feed reads across all five logs against real Postgres, newest first, with an exact total
- [x] 8.4 Confirm the permission arch-fitness test picks up the new key through the manifest

## 9. Verify

- [x] 9.1 `dotnet build Talim.Erp.slnx` clean — zero warnings (`TreatWarningsAsErrors=true`)
- [x] 9.2 `dotnet test Talim.Erp.slnx` all green
- [x] 9.3 Exercise the endpoint against the running stack and confirm the shape, the total and the filters
- [x] 9.4 Confirm no migration, no domain change and no existing endpoint was touched
