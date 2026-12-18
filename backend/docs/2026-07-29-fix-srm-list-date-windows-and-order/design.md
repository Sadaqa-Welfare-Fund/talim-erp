## Context

Four paged list specifications in SRM carry date-range filters, and all four were written the same way:

| Specification | Lower bound | Upper bound | Column |
|---|---|---|---|
| `TasksListSpecification.cs:84-92` | `DueAt >= dueFrom` | `DueAt <= dueTo` | `DateTimeOffset` |
| `NotesListSpecification.cs:54-62` | `CreatedOnUtc >= createdFrom` | `CreatedOnUtc <= createdTo` | `DateTimeOffset` |
| `ProjectsListSpecification.cs:47-55` | `Period.EndDate == null \|\| >= from` | `Period.StartDate <= to` | `DateTimeOffset` |
| `CampaignsListSpecification.cs:57-65` | `Period.EndDate >= from` | `Period.StartDate <= to` | `DateTimeOffset` |

Each is exactly what it says: an instant compared against an instant. Nothing here is a coding mistake — the
mistake is that the API accepts an instant when every caller it has holds a *date*. The asymmetry does the
damage:

```
caller picks 29 Jul, sends 2026-07-29T00:00:00Z on both bounds

  DueAt >= 2026-07-29T00:00:00Z   ──►  matches the whole 29th   ✅ by accident
  DueAt <= 2026-07-29T00:00:00Z   ──►  matches 00:00:00.000     ❌

  ┌───────────────── 29 Jul ─────────────────┐
  │▓                                          │   ▓ = what `<=` selects
  └───────────────────────────────────────────┘
   ↑
   the only instant that matches
```

A one-day filter — the most obvious thing a caller does with two date pickers — returns nothing. And a
narrower window returning *fewer* rows is exactly what a caller expects, so there is no symptom to report.

This is already shipped. `ProjectFilters.vue:37-40` and `campaigns/index.vue:64` both bind a `DatePicker` to
`d.toISOString()` on main today. The tasks frontend, on its own branch, repeats it. It was found on tasks, but
tasks is the third instance, not the first.

The second defect lives in the same closing statement, and it reaches further than the four. `NotesListSpecification.cs:68-69`
orders by `CreatedOnUtc` and then by `Id`, with a comment stating the reason: two rows sharing the ordering
value have no defined relative order, so one can appear on two pages or on none. It is the only paged read in
the module that does this. Of the eleven, ten did not:

| Paged read | Ordered by | Unique? |
|---|---|---|
| Notes list | `CreatedOnUtc`, `Id` | ✅ already correct |
| Tasks list | `DueAt` | ❌ collides constantly — everything is due end-of-day |
| Campaigns list | `Name` | ❌ `HasIndex` without `IsUnique` (`CampaignConfiguration.cs:48`) |
| Contacts list | `Name` | ❌ non-unique (`ContactConfiguration.cs:103`) — a people directory repeats names |
| Partners list | `Name` | ❌ non-unique (`PartnerConfiguration.cs:126`) |
| Projects list | `Code` | ✅ unique (`ProjectConfiguration.cs:26`) |
| 5 × activity log | `OccurredOnUtc` | ❌ the worst case — one transaction stamps several entries identically |

Only the tasks and campaigns rows were found by reading. The other eight surfaced when the fitness function ran
for the first time, which is the argument for writing it rather than fixing the two that were noticed.

The ten catalogue list specifications are outside this entirely: none of them pages. A read that returns its
whole result set has no page boundary for a tied row to fall through, so they are out of scope rather than
exceptions to a rule.

**Constraints.** The Domain layer may not reference EF or Npgsql — enforced by
`Domain_layer_has_no_infrastructure_dependencies`, and the reason `TasksListSpecification` uses BCL string
methods instead of `EF.Functions.ILike`. It *may* reference `SharedKernel`, which is where the existing
catalogue and value-object types the specs already use live. Both defects must therefore be fixed without the
specs learning anything about the database.

## Goals / Non-Goals

**Goals**

- A date-range filter selects the days the caller named, all of them, with no client-side compensation.
- The rule is stated once and shared by all four filters, rather than restated correctly four times.
- Every paged read has a total order, so a row cannot appear on two pages or on none.
- Both rules are verified mechanically, so the fifth list is covered before anyone writes it.

**Non-Goals**

- Timezone-aware windows. UTC days, stated in the spec. A caller who needs "today in Riyadh" is asking for a
  parameter this change deliberately does not add.
- Cursor paging. A tiebreak makes offset paging deterministic against a *stable* set; it does nothing about
  rows inserted between page requests. Different problem, different motivation.
- Changing any stored column. `DueAt`, `CreatedOnUtc` and `Period` stay instants. Only the filter input becomes
  a date.
- Fixing the frontend pickers. Separate branches.

## Decisions

### 1. Filter parameters become `DateOnly?`, not "documented instants"

**Chosen:** the four filter pairs change type on the endpoint, the query, and the specification. The API takes
`?dueFrom=2026-07-29`.

**Rejected — document the convention in `API.md` and let clients send `23:59:59.999`.** Zero code, and that is
its only merit. It leaves the contract saying one thing (`DateTimeOffset`, inclusive) and the correct usage
saying another, discoverable only by reading prose. Four filters today, every future client after. It also
keeps the failure mode that started this: a client that forgets is not wrong at the type level, gets no error,
and returns a plausible empty page.

**Rejected — keep `DateTimeOffset` and normalise a midnight value to end-of-day.** The cheapest-looking fix and
the worst one. It makes the parameter mean different things depending on its value, and it breaks the one
caller who legitimately wants "up to exactly midnight". Magic that cannot be read off the signature.

**Rejected — keep `DateTimeOffset`, make the bound exclusive, rename `*To` → `*Before`.** Honest, and standard
practice for range APIs. Rejected on fit rather than on correctness: it puts the day arithmetic back on the
client (send midnight *of the next day*), which is the same compensation as end-of-day wearing a better name.
Every caller SRM has is a date picker. `DateOnly` is what they actually hold.

The type change is breaking, and cheaply so: an ISO date still binds, and a caller sending a full timestamp now
gets a validation error instead of silently wrong rows. Failing loudly is the point.

### 2. The window is half-open: `[from 00:00, to+1d 00:00)`

The lower bound keeps `>=` and gains nothing; the upper bound moves from `<= to` to `< to.AddDays(1)`.

```
?from=2026-07-29&to=2026-07-30

  2026-07-29T00:00:00Z                     2026-07-31T00:00:00Z
  ├──────────── 29 ────────────┼──────────── 30 ────────────)
  ▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓
  >=                                                        <
```

Half-open over `<= to.AddDays(1).AddTicks(-1)`: an inclusive upper bound has to name the last representable
instant of the day, which depends on the column's stored precision. Postgres `timestamptz` is microsecond;
.NET `DateTimeOffset` is 100ns. A value between the two — possible when a timestamp arrives from a source with
finer resolution — sits above an inclusive bound built from .NET ticks and is silently dropped. Half-open has
no such edge because it never names an endpoint on the inside.

### 3. The days are UTC days, and the spec says so

The parameter carries no offset, so the expansion has to pick one. It picks UTC, and states it.

The alternative is server-local time, which makes the same request return different rows depending on where the
process runs — a property that survives every test on one machine. UTC is also what the rest of the module
already means by a day: `CreatedOnUtc`, `nowUtc` threaded into `OverduePredicate`, `MouSignedOnUtc`.

This is a real limitation, not a costless choice. A user in UTC+3 asking for "today" gets a window shifted three
hours from their day. It is recorded here and in `list-date-windows` as a stated behaviour rather than an
oversight, so the day it stops being acceptable the conversation starts from a decision rather than from a bug
report.

### 4. One shared expansion helper in `SharedKernel`

`DateOnly` → `DateTimeOffset` conversion lives once, beside the other primitives the specs already import from
`SharedKernel`, and each spec calls it. Not four local copies of `new DateTimeOffset(d.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)`:
the whole reason this change exists is that four specs independently expressed the same intent and all four got
it wrong the same way. Restating it correctly four times reproduces the original failure mode with better
initial values.

The helper is pure arithmetic over BCL types, so the Domain layer's no-infrastructure rule is unaffected.

### 5. The bounds are bound explicitly, because the framework binder fails open

*Discovered during implementation, not anticipated when this design was written.*

Changing the parameter type to `DateOnly?` was assumed to be sufficient — a caller sending a timestamp would
get a 400 from the model binder. It does not. Probed against FastEndpoints 8.2.0:

```
?d=2026-07-29           -> 200 {"bound":"2026-07-29"}
?d=2026-07-29T10:00:00Z -> 200 {"bound":"NULL"}     ← no error
?d=garbage              -> 200 {"bound":"NULL"}     ← no error
```

`Query<DateOnly?>(name, isRequired: false)` maps an unparseable value to `null`. For a filter, `null` means
"no bound" — so a malformed date does not narrow the result, it **removes the filter and returns everything**.
That is strictly worse than the defect this change exists to fix: the end-of-day bug returned too few rows,
this returns all of them, and both return 200 with a plausible-looking page.

So `DateOnlyQueryBinder` (in `Talim.Erp.Web`, beside the existing result-to-HTTP helpers) consults the raw
query string and distinguishes three cases the binder collapses into one:

| Input | Meaning | Result |
|---|---|---|
| key absent | no bound requested | `null`, no error |
| `?to=` (present, empty) | a cleared filter field | `null`, no error |
| `?to=2026-07-29T10:00Z` | a bound that will not parse | validation error naming the field |

It parses with `TryParseExact("yyyy-MM-dd", InvariantCulture)` rather than `TryParse`, which would otherwise
accept `29/07/2026` and interpret it by the server's culture — the same class of host-dependent behaviour that
Decision 3 rejects for timezones. Errors accumulate across bounds rather than short-circuiting, so a caller who
malformed both ends learns both at once.

This makes the spec requirement "a value carrying a time component SHALL be rejected" true in fact rather than
by assumption about the framework.

### 6. Ordering terminates on `Id` everywhere — including where it is redundant

`ProjectsListSpecification` orders by `Code`, which is uniquely indexed (`ProjectConfiguration.cs:26`). Its
ordering is already total. It gets `.ThenBy(p => p.Id)` anyway.

The redundant key costs a comparator that never fires. The alternative costs a rule with an exception, and the
exception is the expensive part: "order by a unique column, or else end on `Id`" cannot be checked without
knowing which columns are unique — which lives in EF configuration, in a layer the fitness function should not
have to read, and which can lose its `IsUnique()` in an unrelated commit without the ordering rule noticing.

So the rule is the mechanically checkable one: **the last ordering key is `Id`.** A test can verify that by
inspecting `OrderExpressions`, in one line, forever. A rule a machine can check beats a rule with a documented
exception, and the price here is a sort key on a column already being read.

### 7. The fitness function discovers specifications, it does not list them

`PagedQueryBoundsTests` exists because five paged reads shipped with no bounds and nothing failed — the
validation pipeline fails open. Ordering fails the same way: a missing `ThenBy` is not a compile error, not a
runtime error, and produces correct-looking pages. Same failure shape, same remedy.

The new test instantiates each discovered `Specification<T>` through its constructor with neutral arguments
(nulls for the filters, `1` for the paging), reads `ISpecification<T>.OrderExpressions`, and asserts the final
expression selects `Id`. It carries the same `ExpectedPagedQueryCount` guard `PagedQueryBoundsTests` uses at
line 34, for the same reason: a reflection change that matches nothing would make every assertion vacuously
true, which is the one way a fitness function can fail silently.

## Risks / Trade-offs

**A caller currently sending a full timestamp starts getting 400s** → Intended, and the reason the change is
marked BREAKING. The known callers are the SRM frontend layers, which are on their own branches and send
`d.toISOString()` today; after this lands they send `YYYY-MM-DD` and delete the bridge. Any unknown caller was
already getting silently wrong rows on the upper bound — a 400 is strictly better than that.

**Backend and frontend land at different times in a monorepo with no CI gate** → Between the two merges, a
picker sending `2026-07-29T00:00:00Z` is rejected instead of returning a near-empty page. Visible and
attributable, unlike today's behaviour. Merge order does not need to be coordinated for correctness, only for
noise.

**UTC days are wrong for a non-UTC user** → Stated in `list-date-windows` as behaviour, not left implicit.
Widening to a caller-supplied timezone is additive later: the parameter stays a date, and an optional offset
joins it. Nothing here forecloses that.

**Half-open windows read as an off-by-one to someone skimming** → The `to.AddDays(1)` sits in the shared helper
with the reasoning attached, not inlined in four specs where it would look like a bug four times.

**The ordering test instantiates specifications through reflection, and a constructor signature change breaks
it** → Loudly, at build time, with the type named. That is the failure mode a fitness function is supposed to
have; the alternative is the hand-maintained list this design already rejected.

**Adding a sort key changes query plans** → `Id` is the primary key and already in every index as the heap
pointer. On the tasks list the plan sorts `(DueAt, Id)` instead of `(DueAt)` over the same rows. No new column
is read.
