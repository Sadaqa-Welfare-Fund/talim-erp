## Context

`YEAR` in the project code is the start year today (`period.StartDate.Year` at the one call site). The code
generator already takes an `int year` — the coupling is purely that call site. Making the year an explicit field is
therefore a small structural move with a large conceptual payoff: the code year becomes a stated program year, and
the start date is freed from feeding the code.

## Goals / Non-Goals

**Goals:**
- An explicit, validated `Project.Year` that composes the code.
- Remove every use of the start year for the code.
- Free the start date from the code-feeding set (so a later change can edit it).

**Non-Goals:**
- No `Year` editing (it feeds the code — deferred to the code-regeneration flow).
- No start/end date editing here (that is the next change).
- No rule linking `Year` to the start date — they are independent.

## Decisions

### D1 — `Year` is a stored field; the code composes from it

`Project.Year` (an `int`) is stored and passed to `IProjectCodeGenerator.Compose(year, …)` in place of
`period.StartDate.Year`. The generator is unchanged (it already takes an `int`). The code is still stamped once at
create and never recomputed; only its `YEAR` source changes.

### D2 — Validation split: domain floor, application ceiling

The floor `Year ≥ 2025` is a stable business invariant with no clock, so it lives as a domain guard (a
`MinProjectYear` const) and is duplicated as an application rule for a clean 400. The ceiling `Year ≤ currentYear +
10` needs the clock, so it lives only in the application validator (injecting `TimeProvider`; horizon a named const
`MaxProjectYearsAhead = 10`). This mirrors how the period rule sits in `ProjectPeriod` (domain) plus the create
validator (application).

### D3 — `Year` is create-only; the code-feeding set swaps

`Year` is supplied at create and never edited here. It joins the code-feeding references (campaign, country, type)
that the deferred code-regeneration editor owns — because changing any of them changes the code. The **start year
leaves** that set (the code no longer reads it), so the start date is no longer code-feeding. This change documents
the swap; the next change acts on the freed start date.

### D4 — `Year` independent of the dates

No rule ties `Year` to the start or end date. A project may be `Year` 2026 with a start in 2025 (planned ahead) or
any other combination — the year is the program year, a separate fact. The only date rule remains `start ≤ end`
when an end is present.

## Risks / Trade-offs

- **New required create input** → acceptable (greenfield, single client). Existing create callers must send it; the
  validator's floor rejects the `int` default (0).
- **Migration adds a column** → dev DB recreated, no backfill; a real deployment would backfill `Year` from the
  start year before making the column required.
- **Two places assert the floor (domain + validator)** → intentional: the validator gives the 400, the domain is
  the backstop, exactly as the period rule is arranged.

## Open Questions

None — explicit stored `Year`, validated `2025 ≤ year ≤ currentYear + 10`, create-only, independent of the dates,
start date freed for the next change.
