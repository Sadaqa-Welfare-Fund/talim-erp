## Why

`Partner.RiskLevel` is a value a human picks from a dropdown. It should follow the partner's assessment score:
a high score means low risk, a low score means critical risk.

One correction to that premise before anything else. **`RiskLevel` was never required server-side.**
`CreatePartnerCommand` declares `string? RiskLevel = null`, and `PartnerMappers.ToRiskLevel` ends in
`?? RiskLevel.Low`. The obligation lived in the frontend, as a product rule the form itself labelled as one.

The consequence is the real defect, and it is worse than a redundant field. **A partner nobody has assessed
reads today as `Low` risk** — a false negative on a risk field, produced by a silent default rather than by any
judgement. The system understates the risk of exactly the partners it knows least about.

Deriving the value fixes that. Automating the data entry is the smaller half of the change.

## What Changes

- **`RiskLevel` becomes read-only.** No create or update request accepts it; no command sets it. The sole
  writer is the derivation inside `SetAssessmentScore`.
- **`Unassessed` becomes a real member of the `RiskLevel` SmartEnum**, value `0`, sorting before `Low`. Its
  display name is `Not assessed`.
- **The derivation lives inside `SetAssessmentScore`**, so no code path can move the score without moving the
  risk.
- **Thresholds are domain constants** — `null` → `Unassessed`, `>= 4.0` → `Low`, `>= 3.0` → `Medium`,
  `>= 2.0` → `High`, below → `Critical`.
- **A migration backfills every existing partner**, with a deliberately empty `Down`.
- **A risk transition is written to the partner's activity log**, recording the move between bands.

**Decisions taken here, stated so they can be overridden rather than discovered:**

- **Pure derivation; no manual override.** Risk derived from an assessment and risk judged by a person are two
  different quantities. Squeezing both into one field is the mistake `contactType` vs `primaryForPartnerId`
  already cost this domain. Human judgement that contradicts the score has a home already: `RecommendationSummary`
  and `RedFlags`.
- **`Unassessed` is an enum member rather than a synthetic bucket.** It keeps the column `NOT NULL`: no schema
  migration, no wire-contract change, no null-key crash in `PartnerRepository.CountByAsync`, and the list filter
  and statistics keep working untouched.

  This deliberately contradicts the sibling decision taken the same day for contact statistics, where an
  `Unspecified` bucket was kept synthetic. The reason it flips is the decision above: there, the objection was
  that an enum member becomes **assignable** through create, update and filter. Here there is no write path
  left at all, so only the benefits remain.
- **Derived inside `SetAssessmentScore`, not in a second event handler.** Makes drift structurally impossible.
  A sibling handler would leave drift merely unlikely.
- **Thresholds are constants, not a catalogue.** With the value stored, editing a threshold would silently
  rewrite the risk of the entire base. That is its own feature, with its own confirmation and log — not a side
  effect of saving a catalogue row.
- **Thin evidence is accepted.** One rating on one criterion yields a real risk level. Gating on a minimum
  criterion count would contradict the macro-average philosophy already documented in
  `PartnerAssessmentScoreCalculator`, where a criterion with no ratings never enlarges the divisor. It would
  also stop `RiskLevel` being a function of the score alone, and the count is not stored, so nobody could later
  explain the result from the row.
- **The backfill is total.** Without it a stored `Low` has two indistinguishable provenances — derived from a
  good score, or left over from the old default — and the field loses the trustworthiness the first decision
  exists to give it.
- **A transition is logged.** It is not derivable from the rating line the log already writes.
  `Rated 'Financial controls' 2/5.` never says the partner left `Medium`.
