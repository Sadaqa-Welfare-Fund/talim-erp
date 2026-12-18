## Why

A document, a note and a task each name **exactly one** owner. The aggregates enforce it —
`Document.RequireExactlyOneOwner`, `Note.RequireExactlyOneOwner`, and the same rule on `TaskItem`. One of the
five (four, for a task) owner columns is non-null and the rest are null, on every row, always.

The three list specifications filter those columns as if they were independent dimensions. Each owner filter
adds its own `Query.Where`, and Ardalis accumulates criteria as a conjunction, so:

```
GET /api/documents?partnerIds=A&projectIds=B

  WHERE (PartnerId IS NOT NULL AND PartnerId IN (A))
    AND (ProjectId IS NOT NULL AND ProjectId IN (B))
```

That asks for a row with two non-null owner columns, which the aggregate's own invariant forbids. The query is
**unsatisfiable by construction**: it returns nothing for any data, in any database, forever. Not a narrow
filter — a filter that cannot match. The caller gets an empty page and no indication that the combination it
asked for is the reason.

The reasoning that catches this is already written down, one level too shallow. `DocumentsListSpecification`
says of the ids *within* a single filter:

> a document has one type, one uploader and exactly one owner — so they OR, and must. ANDing two values of a
> single-valued column is unsatisfiable and would return an empty page for every multi-value request, reading
> as a bug.

`PartnersListSpecification` applies the identical argument to `partnerTypeIds`. Both are right, and both stop
at the boundary of one filter. The five owner columns, constrained to exactly-one-non-null, are **one logical
dimension expressed as five columns** — so the same argument runs across the group, and the code does not
run it there.

## What Changes

- **The populated owner filters compose with OR, as one predicate.** A request naming two owner kinds returns
  the documents (notes, tasks) matching **either**, instead of an empty page. Naming three returns any of the
  three.
- **Nothing else changes its composition.** Document type, uploader, assignee, tag, status and the date
  windows keep ANDing with each other and with the owner group. The owner group is the only place where
  mutual exclusivity makes a conjunction meaningless; a tag filter and a status filter narrow each other
  because a task really can be both.
- **A single populated owner filter behaves exactly as it does today.** The OR-fold over one predicate is that
  predicate, so no existing single-owner request changes its result. That is what makes this a bug fix rather
  than a semantic change: the only requests whose answers move are the ones that could only ever answer empty.
- **The three specifications are fixed together.** `DocumentsListSpecification` (five owners),
  `NotesListSpecification` (five) and `TasksListSpecification` (four) carry a copy of the same `Membership`
  helper and the same defect. Fixing one would leave three sibling lists disagreeing about what naming two
  owners means.
- **Specification tests cover the multi-owner case.** None of the three has a test naming two owner kinds in
  one request today, which is precisely why the conjunction survived review — and
  `DocumentsListSpecification` has no specification test file at all, while its two siblings do.

**Decisions taken here, stated so they can be overridden rather than discovered:**

- **OR the owner group rather than rejecting the request.** The alternative is a `400` — "a document has one
  owner, so name at most one owner filter" — which turns a silently empty page into an explicit error and is
  a defensible answer. It is not the one taken: no other filter combination in this API rejects a caller for
  being narrow, and the house precedent already points the other way. `partnerTypeIds` faced the same
  unsatisfiable conjunction and was made to widen, not to 400. Widening is also the more useful answer to the
  question a caller is plausibly asking — "the documents of partner A or project B" is a real question;
  "documents belonging to both" is not a question at all.
- **The owner group is the only group that ORs.** This change does not introduce a general "filters OR now"
  mode, and does not add a caller-selectable `matchAny`. The disjunction is a consequence of the
  exactly-one-owner invariant, not a preference, so it is not offered as a switch — a switch would imply the
  conjunction is a valid choice, and it is not.
- **Tasks are included even though a task has four owners, not five.** The count differs; the invariant and
  the defect do not.

## Capabilities

### Modified Capabilities

- `document-api`: the list's multi-value widening rule extends from the ids *within* one filter to the owner
  filters *across* kinds. Today it says every multi-value filter widens "because each is a single-valued
  column" — true, and it stops one boundary short of the group those columns form.
- `note-api`: the same. Its wording — "every owner filter SHALL widen across the ids supplied" — is the one
  most easily misread as already covering this, which is worth correcting explicitly rather than leaving a
  requirement that appears to mandate behaviour the code does not have.
- `task-api`: the same, over four owner kinds rather than five.

### New Capabilities

None. This changes what three existing requirements mean at their edges; it adds no capability.

## Impact

**Wire behaviour** — no request or response shape changes. Three endpoints change what they return, and only
for requests that are empty today:

| Endpoint | Before | After |
|---|---|---|
| `GET /api/documents?partnerIds=A&projectIds=B` | always empty | documents owned by partner A **or** project B |
| `GET /api/notes?partnerIds=A&taskIds=B` | always empty | notes owned by partner A **or** task B |
| `GET /api/tasks?partnerIds=A&contactIds=B` | always empty | tasks owned by partner A **or** contact B |

The paged total moves with the page, as it already does — the predicate stays inside the specification, so
`CountAsync` and the page keep describing one query.

**Changed code** — the three list specifications and their shared-by-copy `Membership` helper, which must
gain a way to collect the owner predicates and emit one `Where` rather than one per filter. The composition
is built with `System.Linq.Expressions`, already imported and part of the BCL, so the Domain layer takes no
infrastructure dependency and `Domain_layer_has_no_infrastructure_dependencies` still holds.

**New tests** — a multi-owner case for each of the three specifications, plus the specification test file
`DocumentsListSpecification` never had. No existing test asserts the conjunction, so none has to be rewritten
to accommodate the fix; the absence of that test is the finding, not an obstacle.

**Not breaking** — the only behaviour that changes is a result set that was empty by construction. No caller
can be relying on it, because no data could ever have made it non-empty.

**Out of scope:**

- **Reaching through the ownership chain.** A note owned by a task is still not returned by a filter on that
  task's partner. `note-api` states this deliberately — the note names the task and nothing else — and this
  change does not touch it. Widening *across* the owner kinds a caller named is a different question from
  widening *into* owners they did not.
- **The frontend.** Every panel sends one owner kind today, so nothing there is broken and nothing there has
  to move. The fix is for the API's own contract, which a direct caller can and does exercise.
- **Any other filter group.** The catalogue filters on the partner and contact lists AND deliberately, over
  real link tables where a conjunction is satisfiable and meaningful. Nothing here generalises to them.
