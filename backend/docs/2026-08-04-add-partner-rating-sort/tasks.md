## 1. Prerequisites

- [x] 1.1 Confirm `add-partner-assessment-score` is applied — this change extracts its fold and depends on
      `GetCriterionAveragesAsync`
- [x] 1.2 Re-read `TransactionBehavior`. The whole design rests on one property: it flushes the handler's
      writes, **then** drains domain events, **then** flushes again, **then** commits. A recompute placed
      anywhere earlier reads the pre-write state
- [x] 1.3 Read `PartnerLifecycleDomainEventHandlers` for the house shape — handler stages on the same context
      and commits atomically with the command, never loads-and-skips like `sadaqa_erp`'s

## 2. The shared fold

- [x] 2.1 Add a pure fold — `IReadOnlyList<CriterionRatingAggregate>` → `decimal?` — rounding each criterion's
      mean to 2, averaging the rounded values, rounding again. No repository, no DbContext, no I/O
- [x] 2.2 Refactor `GetPartnerAssessmentScoreQueryHandler` to call it instead of folding inline. The per-item
      rounding it already does must come from the same helper, or the endpoint and the column can differ in the
      last decimal
- [x] 2.3 Unit-test the fold alone: empty input → `null`; one criterion → its own mean; the macro example
      (5.00 and 1.00 → 3.00); a value needing rounding at both steps
- [x] 2.4 Confirm `PartnerAssessmentScoreHandlerTests` still passes untouched. It asserts the overall equals
      the mean of the listed averages, which is exactly the property the extraction must preserve

## 3. Domain

- [x] 3.1 Add `Domain/PartnerAssessmentRatings/Events/PartnerAssessmentRatingRecordedDomainEvent` and
      `...RetractedDomainEvent`, each carrying the partner id — that is all a recompute needs
- [x] 3.2 Raise the recorded event from `PartnerAssessmentRating.Create`
- [x] 3.3 Add `PartnerAssessmentRating.Retract()` — registers the retracted event and does nothing else. The
      soft delete itself stays with `DeleteAsync` and the interceptor. Document why the method exists and why
      it is empty of state change: the interceptor rewrites `Remove()` into an update without running domain
      code, so nothing else can raise the event
- [x] 3.4 Add `Partner.SetAssessmentScore(decimal?)`. Guard nothing beyond the range when a value is supplied —
      `null` is valid and means unrated
- [x] 3.5 Update `PartnerAssessmentRatingTests.Aggregate_ExposesNoMutator` to an allow-list containing
      `Retract`, with the reason written in the test. It must still fail for anything that mutates the score or
      the comment — that was the point of the test and stays the point

## 4. The recompute

- [x] 4.1 Add both `INotificationHandler`s under `Application/Features/PartnerAssessmentRatings/Events/`. The
      Mediator generator fails the build (MSG0005) on an event with no handler, so event and handler are one
      unit and neither ships alone
- [x] 4.2 Each handler: load the partner, call `GetCriterionAveragesAsync`, apply the shared fold,
      `SetAssessmentScore`, `UpdateAsync`. Both handlers do the same thing and call the same code — if they
      diverge, one of the two write paths is wrong
- [x] 4.3 A partner that has vanished is a warning and a return, not a throw: the event names a partner the
      command already loaded, so this cannot happen, and failing the commit over it would be worse than
      logging. Follow the defensive shape `PurchaseOrderClosedDomainEventHandler` uses, without adopting its
      best-effort posture — the write here still commits with the transaction
- [x] 4.4 Unit-test both handlers: recording sets the score; retracting lowers it; retracting the last rating
      sets it back to `null`, not `0`

## 5. Persistence

- [x] 5.1 Map `Partner.AssessmentScore` as `numeric(3,2)`, nullable, in `PartnerConfiguration`. Index it — the
      list orders by it, and an unindexed sort re-sorts the table for every page
- [x] 5.2 Generate the migration and add the backfill to it: per-criterion means from
      `PartnerAssessmentRatings` where `IsDeleted = false`, then the mean of those, rounded to 2 at both steps.
      Comment the statement with the fact that it is a second expression of the C# fold and that task 5.3 pins
      them together
- [x] 5.3 Add an integration test that seeds ratings across several criteria and partners, runs the migration,
      and asserts every partner's backfilled column equals the C# fold over the same aggregates — including a
      partner with none, which must stay `null`
- [x] 5.4 Verify the migration diff touches nothing but the new column, its index, and the backfill statement

## 6. The sort

- [x] 6.1 Add `sortBy` and `sortDirection` to `ListPartnersQuery` and its validator. Do **not** validate the
      field name against the allow-list — an unknown value degrades to the default by design, so rejecting it
      would contradict the capability
- [x] 6.2 Add the sort to `PartnersListSpecification` as a switch over the lower-cased field with a `default`
      arm reproducing today's order exactly (name ascending). A client-supplied string must never reach a
      property lookup
- [x] 6.3 Nulls last in both directions: lead the score ordering with
      `OrderBy(p => p.AssessmentScore == null)` before the direction-dependent key. The leading key is
      direction-independent, which is what puts the unrated at the end either way
- [x] 6.4 End **every** arm on `Id`. `PagedQueryOrderingTests` is a fitness function over exactly this and will
      fail the build otherwise — which is the outcome to want, not to work around
- [x] 6.5 Carry `assessmentScore` on `PartnerResponse` and the list row
- [x] 6.6 Accept `sortBy` and `sortDirection` on `ListPartnersEndpoint`, and state in the summary that unrated
      partners sort last in both directions
- [x] 6.7 Integration-test the ordering against real Postgres: descending puts the highest first and the
      unrated last; ascending puts the lowest first and the unrated last; an unknown `sortBy` returns name
      order; partners tied on a score page without repeating or dropping a row

## 7. The property that matters most

- [x] 7.1 Add an integration test asserting the stored column equals the computed overall score: after
      recording a rating, after retracting one, and for a partner rated against a criterion that was later
      retired.
      **Deviation:** not exercised through the Mediator pipeline. No suite in this project runs it — every
      handler test drives handlers directly, because `EfRepository.SaveChangesAsync` only stages. The test
      reproduces `TransactionBehavior`'s ordering by hand (stage → flush → project), which is the property the
      design depends on. That the pipeline dispatches the events at all is covered from the other side:
      `PartnerAssessmentScoreProjectorTests` asserts both write paths register an event and both handlers reach
      the projector, and Mediator's generator fails the build for an event with no handler
- [ ] 7.2 **NOT DONE.** Add the negative case: a command that returns a failure `Result` after staging leaves
      the column untouched. This is `TransactionBehavior`'s own behaviour — it discards staged writes on a
      failure status — and testing it needs the pipeline, which no suite here wires up. Building that harness
      is its own change; the guarantee is not weakened by the gap, only unverified from this side. Left
      unchecked deliberately rather than marked done

## 8. Explicitly not done

- [x] 8.1 No sweeper, no reconciliation job, no admin "recalculate" endpoint. The transaction is the guarantee;
      a second writer would make it ambiguous which value is right
- [x] 8.2 No filtering by score range — `scoreMin`/`scoreMax` are not added. Sorting is what this change is for
- [x] 8.3 No per-criterion column and no sorting by a single criterion's average
- [x] 8.4 Do not change what `GET /assessment-score` computes. It keeps computing from the ratings, which is
      what makes it an independent check on the column rather than a reader of it
- [x] 8.5 Do not touch `RiskLevel` or `DueDiligenceStatus`
- [x] 8.6 No trend, no banding, no weighting

## 9. Definition of done

- [x] 9.1 `dotnet build Talim.Erp.slnx` — zero warnings (`TreatWarningsAsErrors=true`)
- [x] 9.2 `dotnet test Talim.Erp.slnx` — all green; read the output rather than inferring success from a clean
      compile
- [x] 9.3 `openspec validate add-partner-rating-sort` passes
- [x] 9.4 Grep for every place an overall score is produced. There must be exactly two — the shared fold, and
      the SQL backfill that task 5.3 pins to it. A third is the defect this feature exists to avoid
- [x] 9.5 Confirm both rating write paths recompute, by test rather than by reading: the retraction case is the
      one that fails silently if forgotten
