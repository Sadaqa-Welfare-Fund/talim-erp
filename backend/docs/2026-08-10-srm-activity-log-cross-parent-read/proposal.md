## Why

SRM's five activity logs are readable one parent at a time and no other way. Every specification filters by the
owning id (`PartnerActivityByPartnerIdSpecification` and its four siblings), and every index is composite on
`(ParentId, OccurredOnUtc)` for exactly that read.

A system-wide interaction feed asks the opposite question — "what happened lately, anywhere" — and nothing in the
module can answer it. This change makes the five logs readable across parents. It ships no endpoint: it is the
enabling half, split from the feed itself so the index migration lands in a diff a reviewer can weigh on its own.

## What Changes

- Each of the five activity logs gains a **cross-parent read**: the most recent N rows for that log, newest
  first, with no parent filter and with the feed's filters applied — occurrence window, actor, action.
- The read takes a **row count, not a page**. Merging k ordered streams into one global page needs the top
  `pageNumber × pageSize` from each; a per-log page number would answer a different question and merge wrongly.
- Each log also gains a **count under the same filters**, so a composing caller can report an exact total without
  fetching everything.
- **Migration:** an index on `(OccurredOnUtc DESC, Id DESC)` for each of the five tables. The existing composite
  index leads with the parent id and cannot serve an unfiltered ordering, so without this every cross-parent read
  is a sequential scan plus a sort of the whole table.
  - The descending pair matches the order the existing per-parent specifications already use, tiebreak included
    (`paged-query-ordering`).
- Filters are declared once, as a shared input the five reads take, rather than five copies that drift.

No behaviour changes for any existing read: the per-parent specifications, endpoints and indexes are untouched.

## Capabilities

### New Capabilities

- `activity-log-cross-parent-read`: the contract every SRM activity log honours when read across parents — the
  shape of the filters, the top-N (not paged) semantics that make a merge correct, the exact count, and the
  ordering guarantee a merge depends on.

### Modified Capabilities

None. The five per-log capabilities describe the per-parent timeline and its endpoint; this adds a second way to
read the same rows without altering the first. Declaring it once as a cross-cutting capability rather than
repeating a near-identical requirement in five specs follows `paged-query-bounds`, which is shaped the same way
for the same reason.

## Impact

**Domain** (`Services/Talim.Erp.Srm/Domain/<Aggregate>/Specifications/`)
- Five new specifications: `PartnerActivityFeedSpecification` and its Contact, Campaign, Project and Task
  siblings — criteria-only filters plus ordering and `Take`
- A shared filter input for the five (occurrence window, actor, action)

**Application** (`Services/Talim.Erp.Srm/Application/Contracts/Persistence/`)
- Five bespoke repository interfaces gain a recent-rows method and a matching count method

**Infrastructure** (`Services/Talim.Erp.Srm/Infrastructure/`)
- Five repository implementations
- One migration adding five indexes

**Tests**
- Domain unit tests: the specification filters and orders as declared
- Integration tests: the reads return rows across parents, the count matches under the same filters, and the
  ordering is stable enough for a merge

**Unaffected**: no API surface, no permission key, no existing query, no frontend.
