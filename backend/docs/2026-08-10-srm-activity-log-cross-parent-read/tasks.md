## 1. The shared filter input

- [x] 1.1 Add an activity-feed filter type carrying an optional occurrence window (from, to), an optional acting user and an optional action code; place it where all five aggregates' specifications can take it without one aggregate's folder reaching into another's
- [x] 1.2 Document on it that the filters are applied by the database before the row limit, and why filtering after a bounded fetch returns the wrong rows

## 2. Domain — five cross-parent specifications

- [x] 2.1 `PartnerActivityFeedSpecification`: no parent filter, applies the shared filters, orders `OccurredOnUtc` then `Id` descending, takes a row count
- [x] 2.2 The Contact sibling
- [x] 2.3 The Campaign sibling
- [x] 2.4 The Project sibling
- [x] 2.5 The Task sibling
- [x] 2.6 Make the count provably unaffected by the row limit — either keep `Take` outside the specification or give each a criteria-only counting sibling; whichever is chosen, state it in the specification's own documentation

## 3. Application — repository contracts

- [x] 3.1 Add a recent-rows method and a matching count method to `IPartnerActivityLogRepository`, both taking the shared filter
- [x] 3.2 Same on `IContactActivityLogRepository`
- [x] 3.3 Same on `ICampaignActivityLogRepository`
- [x] 3.4 Same on `IProjectActivityLogRepository`
- [x] 3.5 Same on `ITaskActivityLogRepository`

## 4. Infrastructure — implementations and the index

- [x] 4.1 Implement the five methods on the five repositories through the new specifications
- [x] 4.2 Add `(OccurredOnUtc DESC, Id DESC)` to each of the five activity-log configurations, keeping the existing composite index untouched
- [x] 4.3 Generate the migration; confirm it adds five indexes and changes no column

## 5. Tests — domain

- [x] 5.1 Each specification orders newest-first with the id tiebreak
- [x] 5.2 Each applies the occurrence window, the actor and the action, and combines them
- [x] 5.3 Each bounds the result to the requested row count
- [x] 5.4 An absent filter narrows nothing

## 6. Tests — integration

- [x] 6.1 The cross-parent read returns rows belonging to several different parents
- [x] 6.2 Rows written in one transaction, sharing an `OccurredOnUtc`, come back in a stable order across repeated reads
- [x] 6.3 A log with fewer rows than requested returns what it has
- [x] 6.4 Filtering happens before the limit: recent rows outside the window do not hide older rows inside it
- [x] 6.5 The count reports every matching row regardless of the requested row count, and honours the filters
- [x] 6.6 The per-parent reads still return only their own parent's rows, unchanged

## 7. Verify

- [x] 7.1 `dotnet build Talim.Erp.slnx` clean — zero warnings (`TreatWarningsAsErrors=true`)
- [x] 7.2 `dotnet test Talim.Erp.slnx` all green
- [x] 7.3 Confirm the query plan for a cross-parent read uses the new index rather than a sequential scan plus sort
- [x] 7.4 Confirm no endpoint, permission key or existing specification was touched
