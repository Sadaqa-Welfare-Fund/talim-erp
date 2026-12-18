## Context

Five activity logs, one shape, one way to read them:

```
PartnerActivityByPartnerIdSpecification
  Where(log => log.PartnerId == partnerId)
  OrderByDescending(OccurredOnUtc).ThenByDescending(Id)
  Skip((page-1)*size).Take(size)
  AsNoTracking()
```

and one index per table, `(ParentId, OccurredOnUtc)`. Both are exactly right for the per-parent timeline they
were built for, and useless for "what happened lately, anywhere": the index leads with the parent id, so an
ordering with nothing to filter by cannot use it.

The interaction feed that follows this change composes the five logs by dispatching a query per log and merging
the results — the shape `GetSrmOverviewQueryHandler` already established for reading across aggregates in this
module. That composition imposes requirements on what each log must offer, and this change is those requirements
and nothing else.

## Goals / Non-Goals

**Goals:**
- Each log readable across parents, under one shape the five share.
- Semantics a k-way merge can be built on correctly: top-N rather than paged, deterministic ordering, filters
  applied in the database, an exact count.
- The ordering served by an index rather than a scan-and-sort.
- Zero change to any existing read.

**Non-Goals:**
- The feed endpoint, the merge, entity-name resolution, the permission key. All of that is
  `srm-interaction-feed-api`, which this change exists to enable.
- Notes and Documents. They have no activity log yet; when they get one it will honour this same contract.
- A unified `InteractionLogs` table. Still the eventual destination, still not now — see the feed change's design
  for the triggers that would make it necessary.

## Decisions

### Top-N per log, not a page per log

The read takes a row count. This is the decision the whole change turns on, and getting it wrong is subtle
enough to be worth stating plainly.

To serve global page 3 at size 20 — global rows 41 to 60 — a merge needs the top 60 rows of **every** log,
because all 60 could in principle come from one of them. Asking each log for *its* page 3 returns its rows 41–60,
which are not the rows the global page 3 is made of. The result looks plausible and is wrong: rows go missing,
and nothing about the response says so.

The cost is honest and bounded: page P at size S fetches `P × S` rows from each of five logs to return S. It grows
with page depth, which is why the feed bounds how deep a caller may page rather than pretending the cost is flat.

*Alternative rejected — a `SELECT ... UNION ALL` across the five tables, ordered and paged by the database.* It
fetches far less for deep pages, and it is where this ends up if the feed ever outgrows the merge. Rejected for
now on two grounds: it has no precedent in this module, where cross-aggregate reads compose per-aggregate queries
through the mediator; and it depends on EF Core translating a five-way `Concat` of projections into one
statement, which would need proving before anything could be built on it. The merge needs no such proof.

### Filters live in one shared input

The five reads take the same filter object rather than five parameter lists. A feed that composes logs filtering
by subtly different rules reports a total that describes nothing, and the drift would not show up as a failure —
it would show up as a number nobody can reproduce.

### Filters apply before the row limit

`Where` then `OrderBy` then `Take`, in the database. Filtering after a bounded fetch would return "the twenty most
recent rows, of which some match", which for a filtered feed is simply the wrong answer: a log whose recent rows
all fall outside the window would report nothing while holding matching rows just below the cut.

### An exact count per log, so the total is exact

Each log counts its matching rows under the same criteria; the feed sums the five. This is five extra round trips
per request and buys an exact total — a real page count, a real "showing 20 of 340". An estimated or omitted
total would be cheaper and would make the feed's paging controls unable to say where they end.

Ardalis `CountAsync` evaluates criteria only and ignores paging, which is the property the existing per-parent
counts already rely on; the same specification therefore serves the page and the count if the row limit is
applied outside it, or a criteria-only sibling is used. Either is fine as long as the count is provably unaffected
by the limit.

### One index per table, descending on both columns

`(OccurredOnUtc DESC, Id DESC)` matches the read's ordering exactly, tiebreak included, so Postgres can walk it
rather than sort. Ascending would also work — an index scan can run backwards — but declaring it in the order the
query asks for is what makes the intent legible to the next person, and matching the tiebreak is what lets the
whole ordering come from the index rather than a partial sort on top of it.

Five tables, five indexes, one migration. No column changes and no data movement, so it is a fast migration on a
live table.

### The existing composite index stays

It serves the per-parent timeline, which is the read every activity tab makes. Dropping it in favour of the new
one would trade a hot, narrow read for a cold, broad one.

## Risks / Trade-offs

**Write cost of a second index** → Every activity-log insert now maintains two indexes instead of one. Activity
rows are written one or a few at a time inside command transactions, never bulk-loaded, so the added cost per
write is negligible against the transaction it rides in. Accepted deliberately: an audit log is written rarely
relative to how often the feed will be read.

**Deep paging fetches more than it returns** → Inherent to the merge, quantified above. Mitigated by the feed
bounding page depth, and removed entirely by the union or the unified table if either is ever adopted. Flagged
here rather than in the feed change because it is a property of *this* contract's shape.

**Five specifications that must stay identical** → The whole point is that they behave the same; five files that
must not diverge is the failure mode. Mitigated by the shared filter input carrying the actual rules, leaving each
specification with little of its own to get wrong, and by the integration tests asserting the same behaviours per
log.

**A count per log on every request** → Ten round trips per feed page (five reads, five counts) before name
resolution. Acceptable for an audit screen, and it is the price of an exact total. If it ever matters, the counts
are the first thing to make optional.

## Migration Plan

One EF migration adding five indexes. No columns change, no data moves, no backfill. It is reversible by dropping
the five indexes, which restores exactly the previous behaviour — the new reads simply become slow rather than
wrong.

## Open Questions

None. The two that would have been open — how the feed pages, and how it filters by entity type — are answered by
the feed change and do not reach back into this contract: it exposes top-N with filters, and any composing caller
decides the rest.
