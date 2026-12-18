## 1. Prerequisites

- [x] 1.1 Confirm the invariant the whole change rests on: `Document.RequireExactlyOneOwner`,
      `Note.RequireExactlyOneOwner` and the equivalent on `TaskItem` all reject zero owners and more than one.
      If any of the three admits two, the conjunction is satisfiable there and that spec is not part of this
      change
- [x] 1.2 Read `DayWindow`'s class comment before writing the helper. It is the precedent for where this lives
      and why, and it names the failure mode this defect shares — a narrower result reads as expected, so
      nothing surfaces
- [x] 1.3 Read the header comment of `NotesListSpecificationTests`. It states that the spec unit tests evaluate
      in memory and prove meaning rather than translation; task group 5 exists because of it
- [x] 1.4 Confirm no existing test asserts the multi-owner conjunction, so nothing has to be rewritten to
      accommodate the fix. Expect none — its absence is the finding

## 2. The shared fold

- [x] 2.1 Add the owner-group OR-fold to `Shared/Talim.Erp.SharedKernel/Common/`, beside `DayWindow`. It takes
      the candidate predicates and returns one combined predicate, or null when none were supplied
- [x] 2.2 Only populated filters contribute a disjunct. Make "the caller did not name this kind" a property of
      the fold rather than a guard each caller writes — a kind left unnamed must neither widen nor restrict,
      and that is the term a fourth caller would forget
- [x] 2.3 Rebind each predicate's body onto one `ParameterExpression` with an `ExpressionVisitor` before
      folding with `OrElse`. Folding bodies that still reference their own parameters produces a tree that
      compiles and cannot be translated
- [x] 2.4 Document why it lives in SharedKernel rather than in one of the specs: three specifications derived
      this independently and all three got it wrong the same way, which is `DayWindow`'s argument exactly
- [x] 2.5 Confirm the helper touches nothing in `InfrastructureDependencies` — `System.Linq.Expressions` is BCL,
      so `Domain_layer_has_no_infrastructure_dependencies` still holds for every Domain caller

## 3. Fold unit tests

- [x] 3.1 Unit-test the fold directly, not through a specification. This is the piece most able to look correct
      and not be
- [x] 3.2 No predicates yields null — the caller emits no `Where` at all, which is what leaves an unfiltered
      list unfiltered
- [x] 3.3 One predicate yields that predicate's meaning unchanged. This is the property every existing
      single-owner request depends on
- [x] 3.4 Several predicates admit exactly the union — each disjunct's matches, and nothing else
- [x] 3.5 A predicate for a kind that was not supplied contributes nothing. Assert it does not widen **and**
      does not restrict; getting the second wrong turns an unnamed kind into an empty-set filter

## 4. The three specifications

- [x] 4.1 `DocumentsListSpecification` — collect the five owner predicates, fold them, emit **one** `Where`.
      The `Membership` helper keeps serving type and uploader, which still AND
- [x] 4.2 `NotesListSpecification` — the same over its five owners, author and the written-date window
      unchanged
- [x] 4.3 `TasksListSpecification` — the same over its four owners. Tag ids keep their AND: tags are a link
      table, so requiring both is satisfiable and is the existing documented semantic
- [x] 4.4 Update the comment above the owner filters in all three. It currently states the right rule for ids
      within one filter; it has to say the rule runs across the kinds too, or the next reader concludes the
      code already does what it says
- [x] 4.5 Confirm the predicate stays inside the specification in all three, so `CountAsync` and the page keep
      evaluating one query. A filter the count cannot see is the defect these files were written to avoid

## 5. Specification tests

- [x] 5.1 Create `DocumentsListSpecificationTests` — it does not exist, while both siblings have one. Cover the
      owner filters it never had, not only the new case
- [x] 5.2 Each of the three: two owner kinds return the union rather than an empty page
- [x] 5.3 Each of the three: three owner kinds (two for tasks, if the fixture is cheaper) widen the same way
- [x] 5.4 Each of the three: one owner kind alone returns exactly what it returned before. This is the
      regression guard for every request that exists today
- [x] 5.5 Each of the three: a non-owner filter still narrows the widened group — type, author or status ANDs
      against the union rather than joining it
- [x] 5.6 `NotesListSpecificationTests`: naming two owner kinds does **not** reach through the chain. A note
      owned by a task belonging to a named partner stays out, which is the boundary most at risk of being
      widened by accident here

## 6. Translation tests

- [x] 6.1 Cover the multi-owner query against real Postgres in the persistence suites — the spec unit tests
      evaluate in memory and cannot fail on an untranslatable tree
- [x] 6.2 `DocumentPersistenceTests`, `NotePersistenceTests`, `TaskPersistenceTests`: one multi-owner list each,
      asserting the union comes back
- [x] 6.3 At least one of them asserts the paged total equals the rows walked across all pages under a
      multi-owner filter — the property that breaks if the predicate ever leaves the specification

## 7. Explicitly not done

- [x] 7.1 Do not add a caller-selectable `matchAny`/`matchAll`. The disjunction follows from an invariant, and a
      switch would imply the conjunction is a valid choice
- [x] 7.2 Do not make any non-owner filter OR. Type, uploader, assignee, status, priority, tags and the date
      windows are each satisfiable alongside an owner, so their conjunction is meaningful
- [x] 7.3 Do not widen into owners the caller did not name. `note-api` forbids reaching through the ownership
      chain, and widening across named kinds must not be mistaken for it
- [x] 7.4 Do not touch the catalogue filters on the partner or contact lists. They AND over real link tables,
      where a conjunction is satisfiable
- [x] 7.5 Do not extract a shared owner-filter type for the five id sets. Three instances justify the fold and
      not obviously the stronger abstraction; it is left for the fourth aggregate that needs it

## 8. Definition of done

- [x] 8.1 `dotnet build Talim.Erp.slnx` — zero warnings (`TreatWarningsAsErrors=true`)
- [x] 8.2 `dotnet test Talim.Erp.slnx` — all green, including the architecture suite
- [x] 8.3 `openspec validate widen-owner-filters-across-kinds` passes
- [x] 8.4 `GET /api/documents?partnerIds=A&projectIds=B` returns the union against a seeded database, where it
      returned an empty page before
- [x] 8.5 Every single-owner request returns exactly what it returned before the change — verified by the
      tests in 5.4 rather than by inspection
