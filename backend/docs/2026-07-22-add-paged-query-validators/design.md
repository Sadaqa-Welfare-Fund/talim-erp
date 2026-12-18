## Context

Eight reads in the SRM module return a page. Each builds a specification that ends in
`Skip((pageNumber - 1) * pageSize).Take(pageSize)`. Three of them — partners, contacts, campaigns — carry a
FluentValidation validator bounding the input. Five do not: the projects list and all four activity reads.

The five unguarded ones are not obviously broken from the outside. `ValidationBehavior` short-circuits when
no validator is registered for a request type:

```csharp
if (!_validators.Any())
{
    return await next(request, cancellationToken).ConfigureAwait(false);
}
```

Validators reach DI through `AddValidatorsFromAssembly` in `SrmModuleExtensions.cs:87`. A validator that was
never written is simply never scanned, so the pipeline forwards the request untouched. Nothing warns. The
gap is invisible at build time, at test time, and at runtime until a caller sends a bad page.

The endpoints do not defend the boundary either — all five read paging identically, applying a default but
no clamp:

```csharp
Query<int?>("pageSize", isRequired: false) ?? 20
```

The three existing validators are character-for-character the same rule, comment included, differing only in
the query type name. That tells us the rule is settled and the omission is coverage, not disagreement.

Reviewing the specs surfaced a second, quieter finding: **no spec states the bounds**, not even for the
three correct implementations. `project-api`, the four `*-activity-log` specs and the two `*-list-filters`
specs describe filtering, ordering and counting; none mentions a page ceiling. The rule has lived in code
only. That absence is why the next paged read was free to omit it, five times over.

## Goals / Non-Goals

**Goals:**

- Give the paging rule one written home, so it is specified once rather than re-derived per module.
- Close the five gaps with validators identical in behavior to the three that exist.
- Prove the bounds hold on every paged read, discovered rather than enumerated, so neither a missing
  validator nor a wrong one can pass unnoticed.

**Non-Goals:**

- Changing the bounds themselves. `1..100` and `pageNumber >= 1` are what the three shipped validators
  enforce and what this change propagates. Debating the ceiling is separate work.
- Refactoring the three existing validators into a shared base. Considered and rejected below.
- Adding filters, sorting, or cursor paging to any read. `GET /api/projects` has no `sortBy` and `status` is
  single-valued; both are real gaps and both are out of scope here.
- Touching the catalogue reads. They neither page nor `Skip`/`Take` — they return the full set by design.
- Clamping at the endpoint layer.
- Auditing or changing frontend callers. See D4.

## Decisions

### D1: Five copied validators, not a shared base class

The obvious de-duplication is an `IPagedQuery` interface plus a `PagedQueryValidator<T>` base, collapsing
eight validators into one rule. Rejected for now.

A base class requires modifying all eight query records to implement the interface and rewriting the three
validators that are currently correct. That puts working, shipped code in the diff to fix code that is
missing. The change stops being "five files added, nothing modified" and becomes a refactor touching every
paged read in the module.

Copying keeps the diff strictly additive: five new files, zero modified. It matches the pattern a reader
already finds in three places, so nothing new has to be learned. The cost is a fourth, fifth, sixth… copy
of a nine-line rule.

The tolerance for that cost is bounded by D3 — the conformance test executes every copy against the same
cases, so a divergent copy fails rather than lurking. Duplication that is enforced is a maintenance
annoyance; duplication that is unenforced is this bug. If the copies later become genuinely painful, the
base-class refactor is a clean follow-up with all eight already correct and a test proving it stays that way.

### D2: The bounds belong to one new capability, not to each affected spec

The alternative is a delta on each of the seven specs that touch a paged read, adding a bounds requirement
to every one. Rejected: it restates the same rule seven times and leaves the eighth paged read — whichever
ships next — with no spec to inherit from.

`paged-query-bounds` states the rule once, applying to every paged read. The existing specs keep describing
what their list returns and how it is filtered; they do not change, because their requirements do not
change. This is why the proposal lists no modified capabilities.

### D3: One parameterised conformance test, not an existence check plus per-module tests

The rule cannot be enforced at runtime — the fail-open pipeline is precisely what hid the gap. It has to be
enforced where a missing or wrong validator is visible: the test suite.

The first shape considered was a fitness function asserting each paged query *has* a registered validator,
paired with hand-written bound tests for a couple of representative queries. Rejected once D4 made the
backend the sole enforcement point. That shape proves existence for all and behavior for some, leaving the
rest correct by assumption — and "they are identical copies, so checking one covers all" is the exact
reasoning that produced five unguarded queries. It fails the same way twice.

The chosen shape is one parameterised test that:

1. discovers every paged query type,
2. resolves its `IValidator<T>` from the container,
3. asserts every out-of-bounds combination is rejected and an in-bounds one accepted.

It subsumes the existence check — a query with no validator fails at step 2 — and closes the divergence gap,
since a validator with the wrong ceiling fails at step 3. It also covers the three already-correct
validators, which today have no such proof.

Detection needs a reliable marker for "this query is paged". Options:

- **Name convention** (`List*Query`) — rejected. `ListCountriesQuery` is not paged; a paged query named
  otherwise escapes.
- **Presence of `PageNumber`/`PageSize` properties** — workable but structural, matching on shape.
- **Return type `IRequest<Result<PaginationResult<T>>>`** — chosen. `PaginationResult<T>` exists for exactly
  one purpose, and every paged query in the module already returns it. A query that returns a page cannot
  avoid naming the type; a query that does not return one cannot accidentally match.

Discovery rather than a hand-maintained list is what makes the next paged read covered by default. A list
would need someone to remember — the same someone who did not remember the validator.

It belongs in `Talim.Erp.Architecture.Tests`, alongside the existing fitness functions — the project already
holds rules described there as "guardrails an AI agent (or a human) hits at build/test time instead of only
in code review." This is the same kind of rule.

### D4: The backend is the sole enforcement point

No client-side clamping is assumed or relied on. Every request arriving at a paged endpoint is treated as
arbitrary, whether it came from the first-party frontend, a script, or a stale mobile build.

This is a deliberate narrowing of scope: no frontend audit gates this change, and no caller is coordinated
with before it merges. The API publishes `1..100` and enforces it; a client sending more is wrong and gets a
400. The alternative — checking what callers currently send and widening or staging the rollout around them
— makes the contract a function of its current consumers, which is how a ceiling ends up unenforceable.

The consequence lands on D3. Sole enforcement means the enforcement must be proven mechanically rather than
by reading five nearly identical files and judging them correct. That is why D3 grew from an existence check
into a behavioral one; the two decisions are a pair, and weakening either re-opens the gap.

### D5: Delete the dead paging subsystem rather than adopt it

`SharedKernel` already contains a complete paging design: `SpecificationBuilderExtensions.ApplyPaging`
clamps `pageSize` to `MaxPageSize = 200` and computes the offset in 64-bit to prevent exactly the
overflow D3 tests for, and `PaginationExtensions.ToPaginationResultAsync` exists, in its own words, "so
every list feature returns a consistent `PaginationResult` instead of hand-rolling the count/list/assemble
dance per handler". Neither has a single caller. All eight specifications hand-roll `Skip/Take`, and all
eight handlers construct `PaginationResult` directly — which that record's own comment warns bypasses its
constraints.

Adopting it was considered and rejected. It clamps where this change rejects, and those are not two
implementations of one rule, they are two different contracts: `pageSize=1000` either returns 200 rows or
returns a 400, and the API cannot publish both. D4 already chose rejection, on the grounds that a ceiling
which silently absorbs an oversized request is a ceiling nobody can observe.

Worse, a silent clamp underneath the validators would mask the failure mode this whole change exists to
close. A paged read with no validator would return 200 rows instead of the table — less damage, but the
same invisible gap, and the conformance test in D3 would still pass because it exercises validators rather
than the query path. The bug being fixed here was hidden by a fail-open pipeline; adding a fail-quiet
clamp beneath it recreates the same class of hiding place.

`MaxPageSize = 200` is also a second answer to a question this change answers with `100`. Identity spells
the same ceiling a third way, as a `const MaxPageSize = 100` on `ListUsersQueryValidator`. Deleting the
dead one leaves the number stated where it is enforced.

This is the one place the change is not strictly additive, against D1's preference. The cost is bounded: it
is a deletion of code with zero callers, which the compiler verifies. Leaving it in place would ship a PR
that answers "what is the maximum page size" twice, differently, in the same commit that introduces the
requirement saying the bound has one home.

## Risks / Trade-offs

**A caller currently sending `pageSize > 100` starts getting 400s** → Accepted, not mitigated, per D4. The
ceiling is unchanged on the three lists that shipped with it, so no client can have been treating `>100` as
an API-wide guarantee. A first-party caller that breaks is a caller that was exceeding a documented bound.
The failure is loud and immediate — a 400 with the field named — rather than silent, so it surfaces on first
use rather than in production data.

**A rejected page is a 400 where it used to be a 200 with data** → For `pageSize=0` this is strictly better:
today it returns an empty page indistinguishable from "no matches", which is a bug that hides itself. For an
oversized page it is a correctness/robustness trade the three existing lists already made.

**Six near-identical copies of a nine-line rule drift apart** → D3 executes every copy against the same
cases, so a drifted copy fails the suite. This is the risk D1 explicitly leans on D3 to cover; if D3 is ever
weakened to an existence check, D1 must be revisited in the same change.

**The conformance test's reflection breaks if the paged return shape changes** → It keys on
`PaginationResult<T>`. Changing the pagination envelope would break the test loudly rather than silently
disabling it, which is the right failure direction. A test that silently discovers zero types is the real
hazard — the test should assert it found a non-zero, plausible number of paged queries.

**Resolving validators from the container couples the test to DI wiring** → Intentional. The bug being
fixed is precisely that a validator can be absent from the container while the code looks complete;
resolving through DI is what makes that visible. The cost is a slower, less isolated test than instantiating
validators directly.

## Migration Plan

No data migration, no DI change, no configuration. Validators are picked up by the existing
`AddValidatorsFromAssembly` scan; adding a file is sufficient to activate it.

Deploy is a single unit, with no client coordination (D4). Rollback is deleting the five validator files —
the endpoints revert to their current unbounded behavior with no residue.

Suggested order: write the conformance test first and watch it fail naming exactly the five unguarded types
while the three guarded ones pass. That confirms both the discovery and the assertions work before any
validator makes it green, rather than writing a test that has never failed.

## Open Questions

- Is `100` the right ceiling for the activity reads specifically? They back a timeline pane, which may want
  deeper scroll than a table page. Inherited from the list validators without independent justification —
  worth revisiting, but not in this change.
- Should `PaginationResult<T>` eventually carry the bounds as a documented API contract (OpenAPI parameter
  constraints), so callers can discover `1..100` without reading a 400? Complements D4 rather than changing
  it; out of scope here.
