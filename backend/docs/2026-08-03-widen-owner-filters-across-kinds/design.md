## Context

Three list specifications — `DocumentsListSpecification`, `NotesListSpecification`, `TasksListSpecification` —
filter a polymorphic owner. Each aggregate enforces exactly one owner (`RequireExactlyOneOwner`, and the
equivalent on `TaskItem`), so one of five columns (four for a task) is non-null on every row and the rest are
null.

All three express the owner filters through a copy of the same private helper:

```csharp
private void Membership(IEnumerable<Guid>? ids, Func<List<Guid>, Expression<Func<T, bool>>> build)
{
    var set = NonEmpty(ids);
    if (set.Count > 0)
    {
        Query.Where(build(set));      // ← one Where per filter; Ardalis ANDs criteria
    }
}
```

Two owner filters therefore produce a conjunction over two mutually exclusive columns. Unsatisfiable by
construction, empty for any data.

Three facts about the current code shape the design more than anything else:

**The three helpers are copies, not a shared abstraction.** Fixing the composition in one file leaves two
identical defects and three sibling lists disagreeing on what naming two owners means.

**`DayWindow` already records what happens when list specifications restate the same intent.** Its doc says
four specifications independently expressed "records from this day to that day", all four got the upper bound
wrong the same way, and *"a narrower window returning fewer rows is exactly what the caller expected, so
nothing surfaced"*. That is this defect's failure mode verbatim: an empty page reads as "no matches", and
nothing surfaces. `DayWindow` exists in `SharedKernel.Common` because restating the arithmetic per
specification would reproduce the failure with better starting values.

**The specification unit tests cannot see SQL.** `NotesListSpecificationTests` evaluates with
`spec.Evaluate(source)` over arrays, and says so: *"Evaluated in memory: this proves the filter's meaning, not
its SQL translation."* A composed expression tree that EF cannot translate would pass every unit test in the
suite.

## Goals / Non-Goals

**Goals:**

- Make a request naming two owner kinds return the union, not an empty page.
- Leave every single-owner request byte-identical in result, so the fix is provably confined to queries that
  could only ever answer empty.
- State the composition once rather than three times, on the grounds `DayWindow` already established.
- Keep the predicate inside the specification, so `CountAsync` and the page keep describing one query.
- Prove the composition survives translation to SQL, which the existing test layer structurally cannot.

**Non-Goals:**

- A caller-selectable `matchAny` / `matchAll` mode. The disjunction follows from an invariant, not a
  preference; offering a switch would imply the conjunction is a valid choice.
- Changing how any non-owner filter composes. Type, uploader, assignee, status, priority, tags and the date
  windows keep ANDing, because each is satisfiable alongside an owner.
- Reaching through the ownership chain. A note owned by a task stays unreachable by that task's partner id —
  `note-api` states this deliberately, and widening across kinds the caller *named* is a different operation
  from widening into kinds they did not.
- The catalogue filters on the partner and contact lists. Those AND over real link tables where a conjunction
  is satisfiable and meaningful. Nothing here generalises to them.

## Decisions

### The owner group becomes one predicate, composed by a shared OR-fold

```
before                                   after
──────────────────────────────────       ──────────────────────────────────
Where(partner ∈ P)                       Where( partner ∈ P
Where(campaign ∈ C)          ──▶                OR campaign ∈ C
Where(project ∈ J)                              OR project ∈ J )
   ⇒ AND ⇒ unsatisfiable                    ⇒ OR ⇒ the union

Where(type ∈ T)                          Where(type ∈ T)      ← unchanged, still ANDs
```

Only the owner filters carrying ids join the fold. An owner kind the caller did not name contributes no
disjunct — it must not widen the result, and it must not restrict it either.

When no owner filter is populated, no owner predicate is emitted at all, exactly as today. When one is
populated, the fold over a single predicate *is* that predicate, which is what makes every existing
single-owner request bit-identical.

### The fold lives in `SharedKernel.Common`, beside `DayWindow`

Three specifications need it and three specifications already got this wrong independently. `DayWindow` is the
precedent and the argument: the same intent restated per specification is how the last one of these shipped.
The three specs already carry `using Talim.Erp.SharedKernel.Common;` and already call `DayWindow`, so nothing
new is reached for.

`System.Linq.Expressions` is BCL and already imported at line 1 of each spec. The arch test forbids
`Microsoft.EntityFrameworkCore`, `Microsoft.AspNetCore`, `Npgsql`, `FastEndpoints`, `Wolverine`, `Quartz` and
`MailKit` in a Domain namespace — an expression helper touches none of them, so
`Domain_layer_has_no_infrastructure_dependencies` continues to hold.

*Alternative considered:* an inline guarded lambda per specification —

```csharp
Query.Where(d =>
    (partners.Count > 0 && d.PartnerId != null && partners.Contains(d.PartnerId.Value))
 || (campaigns.Count > 0 && d.CampaignId != null && campaigns.Contains(d.CampaignId.Value))
 || …);
```

No expression plumbing, and readable in place. Rejected on two counts. It is the same logic written three
times, which is the thing `DayWindow` exists to have stopped. And the `Count > 0` guards are load-bearing
rather than decorative — they are what excludes an unnamed kind — so a fourth list copying the shape can drop
one and silently widen into an owner nobody asked for. A helper makes "only the populated ones" a property of
the fold rather than a term someone has to remember to write.

### Parameter rebinding, because each predicate owns its own lambda parameter

`Expression.OrElse` over two lambda *bodies* is invalid while each body still references its own
`ParameterExpression`. The fold rebinds every body onto one parameter with an `ExpressionVisitor`, then folds
with `OrElse` — the standard PredicateBuilder shape, and well-trodden ground for EF translation.

This is the part of the change most able to look correct and not be, so it gets unit tests of its own, against
the fold rather than through a specification: an empty input yielding null, one predicate yielding itself, and
several folding to a disjunction that admits exactly the union.

### Widening rather than rejecting the request

The coherent alternative is a `400` — "a document has one owner; name at most one owner filter" — which turns a
silently empty page into an explicit error. Not taken.

`PartnersListSpecification` met the identical unsatisfiable conjunction on `partnerTypeIds` and was made to
widen, not to reject:

> ANDing two type ids is unsatisfiable, so it would return an empty page for every multi-value request and read
> as a bug. Membership is the only meaningful semantic here.

That is the house answer to this exact shape, one level down. Widening is also the answer to the question a
caller is plausibly asking: "the documents of partner A or project B" is a real question, while "documents
belonging to both" is not a question at all. And no other filter combination in this API rejects a caller for
being narrow, so a `400` here would be the surprising member of its own family.

### Translation is proved against Postgres, not in memory

The specification unit tests evaluate LINQ-to-objects and say so. A composed tree that EF cannot translate
passes all of them and fails at runtime — and this file already carries a scar from that class of problem, in
the comment explaining why the search predicate stays on BCL string methods rather than `EF.Functions.ILike`.

So the multi-owner case is covered twice, deliberately: a unit test per specification for the *meaning*, and at
least one integration test against a real database for the *translation*. The persistence suites
(`DocumentPersistenceTests`, `NotePersistenceTests`, `TaskPersistenceTests`) are where the second lives, on the
same division of labour `NotesListSpecificationTests` already documents.

## Risks / Trade-offs

**A composed expression tree EF cannot translate** → The single real risk, and the reason the integration test
is not optional. The rebind-and-`OrElse` shape is standard and each disjunct is a plain column test, so the
expectation is that it translates cleanly; the test is what turns that expectation into a fact.

**A disjunction over five nullable columns is less index-friendly than one equality** → Postgres may choose a
bitmap-or across the owner indexes, or fall back to a scan. At directory scale — thousands of documents — this
does not register, and it only applies to the multi-owner request, which returns nothing at all today. If the
tables ever stop being directory-sized, the fix is an index on the owner columns, not a redesign.

**Someone reads "owner filters OR" as "filters OR"** → The specification deltas state the boundary explicitly
and each carries a scenario pinning a non-owner filter still narrowing the widened group. The fold helper is
named for the owner group rather than for generic disjunction, so a caller reaching for it to OR two unrelated
filters has to rename it first.

**The three specs drift again later** → Partly mitigated by the shared fold, but a fourth polymorphic-owner
aggregate would still have to remember to use it. The specification deltas are the durable statement; the
helper only makes the right thing the easy thing.

**No test currently asserts the conjunction, so nothing objects to the fix** → Read as a risk rather than a
convenience: the absence is why this survived review. The change adds the missing coverage in all three
specifications, including the specification test file `DocumentsListSpecification` never had.

## Migration Plan

No migration. No schema change, no data change, no request or response shape change.

The only behaviour that moves is a result set that was empty by construction, which no caller can be relying on
because no data could have made it non-empty. Deployment is the code change; rollback is reverting it.

## Open Questions

None blocking. One is noted rather than resolved: whether a **fourth** polymorphic-owner aggregate should be
prevented from re-deriving this by construction — for example a shared owner-filter type carrying the five
optional id sets, so the composition cannot be expressed wrongly. Three instances is enough to justify the
shared fold and not obviously enough to justify a shared type, so this change stops at the fold and leaves the
stronger abstraction for the aggregate that would be the fourth to need it.
