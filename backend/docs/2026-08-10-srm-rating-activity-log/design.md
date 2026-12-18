## Context

SRM keeps five per-aggregate activity logs (`PartnerActivityLogs`, `ContactActivityLogs`, `CampaignActivityLogs`,
`ProjectActivityLogs`, `TaskActivityLogs`), all of the same shape, all written by `INotificationHandler`s reacting
to same-module domain events, all committed atomically with the state change through `TransactionBehavior`.

`PartnerAssessmentRating` is the one SRM aggregate that raises domain events and appends nothing. Its two events
already exist and already have handlers — `PartnerAssessmentScoreProjectionHandlers` recomputes the partner's
stored score from them. What is missing is a second consumer.

Both events currently carry `PartnerId` and nothing else, by an explicit decision recorded on the event itself:

> *"Carries the partner id and nothing else — the handler recomputes that partner's score from the ratings, so
> the rating's own values would only be a second copy of data it is about to read anyway."*

That reasoning holds for exactly one consumer — the projector, which reads all of a partner's ratings anyway. It
stops holding the moment a second consumer exists that does **not** read the ratings and only wants to describe
the single act that happened.

## Goals / Non-Goals

**Goals:**
- A partner's activity log records ratings being recorded and retracted, naming the criterion and the score.
- The description survives a criterion being renamed, deactivated or reassigned afterwards.
- The recording path costs no additional database round trip.
- The change is additive: no migration, no API surface, no permission key, no frontend work.

**Non-Goals:**
- Fixing the score projector's N-recomputes-per-batch behaviour. Pre-existing, untouched here, worth its own
  change.
- A unified cross-aggregate interaction log. That is the larger track this change feeds; this one writes to the
  partner log that already exists, and those rows carry over when consolidation happens.
- Logging reads of ratings, or the assessment score changing as a consequence. The score is a projection; the act
  is the rating.

## Decisions

### Widen the event payloads rather than query from the log handler

Both events gain `AssessmentCriterionId`, `CriterionName` and `Score`.

*Alternative rejected — leave the payload alone and have the log handler load the rating and its criterion.* It
would put two queries per event inside a handler whose only job is to write one row, and in the batch case that
is two queries per entry. It also makes the log handler heavier than the projection handler it sits beside, which
inverts their relative importance.

*Alternative rejected — generic descriptions ("Assessment rating recorded.").* Free, and nearly worthless: the
whole reason to log a judgement is to know which judgement.

The comment on the event that argues against a payload is updated as part of this change, not left to contradict
the code. Its premise — one consumer, which reads the ratings anyway — is what this change falsifies.

### The criterion name is a snapshot, not a lookup

The name is copied onto the event and into the description, then frozen in the log row. An audit trail records
what was true when the act happened; resolving the name at read time would let a later rename silently rewrite
history. This matches how the module already treats catalogue references it must report on
(`catalogue-retired-values`).

### The recording path pays nothing; the retraction path pays one lookup

`CreatePartnerAssessmentRatingCommandHandler` already loads every named criterion into a `byId` dictionary to
validate the submission — the name is in hand, and passing it costs zero queries.

`RetractPartnerAssessmentRatingCommandHandler` holds the rating (so the criterion id and score) but not the
criterion's name. It gains an `IAssessmentCriterionRepository` dependency and one lookup.

*Alternative rejected — resolve the name in the log handler for the retract case only.* Asymmetric: the aggregate
method would take the name on one path and not the other, and the "why is it different here" question would
outlive everybody who could answer it.

### `Retract` takes the criterion name as a parameter

The aggregate holds `AssessmentCriterionId`, not the name — a criterion is another aggregate, and this one does
not navigate to it. So `Retract(nowUtc)` becomes `Retract(nowUtc, criterionName)`, mirroring `Create`, which
already receives everything it records.

### One row per criterion judged, not one per submission

Recording is a batch command. Per-rating events are what the aggregate raises, and per-criterion rows are what a
reader wants: "rated Financial Controls 4/5, rated Governance 2/5" is the content. A per-submission row would
have to summarise, and a summary of judgements is the thing the log exists to avoid.

Follows from that: a refused submission appends nothing, because the handler collects every refusal before
staging anything, so no rating is created and no event is raised.

### Write through `IPartnerActivityLogRepository`, in a new handler file

New handlers live in `Application/Features/PartnerAssessmentRatings/Events/PartnerAssessmentRatingActivityLogHandlers.cs`,
beside the projection handlers rather than inside them. Two handlers per event is the ordinary Mediator shape and
needs no coordination — each stages its own write on the module `DbContext` and `TransactionBehavior` flushes both.

## Risks / Trade-offs

**Event payload is public to every future consumer** → The widened payload is read by two handlers today. A third
consumer wanting something the payload lacks faces the same decision again. Accepted: the payload now carries what
identifies the act, which is the stable part; anything derived stays derivable.

**Batch volume** → A twenty-entry submission appends twenty log rows in one transaction. That is intended (see
above), but it means the partner activity tab's first page can be filled by a single assessment session. Accepted:
the tab is paged at five and reads newest-first, so it degrades to "scroll past the assessment", not to a broken
screen.

**One extra query on retraction** → Retraction is a rare, single-record, user-initiated operation. One lookup is
not a path worth optimising.

**Description length** → `PartnerActivityLog.MaxDescriptionLength` is 500 and the factory truncates. A criterion
name is catalogue-bounded and far shorter, so the composed description cannot realistically approach the cap.
Truncation stays the backstop it already is.

**Two handlers on one event, ordering unspecified** → The projection handler and the log handler both react to the
same event and neither reads the other's writes. Order is irrelevant by construction; the risk is a future handler
that is not order-independent. Not mitigated here beyond keeping both handlers side-effect-local.

## Migration Plan

None. No schema change: `PartnerActivityLogs` exists and its shape is unchanged. No backfill — historical ratings
predate the log and inventing rows for them would fabricate an actor and a timestamp the system never observed.

Rollback is deleting the two handlers; the widened event payload is inert without a consumer.

## Open Questions

None blocking. Two answered during exploration and recorded here so they are not reopened:

- *Should the retraction description carry the retracting user?* No — the actor comes from the audit columns
  (`CreatedBy`), the way every other row on this log carries its actor.
- *Should the score projector's N-recomputes-per-batch be fixed here?* No — separate concern, separate change.
