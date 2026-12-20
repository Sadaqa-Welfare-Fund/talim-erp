## Context

`ChangeProjectStatusCommand` carries one `Reason` that the handler routes to two different columns:

```
ChangeProjectStatusCommandValidator   Reason → NotEmpty, and only When target == Rejected
          │
          ▼
Handler:53   target == Rejected   → project.Reject(actor, request.Reason!, nowUtc)  → RejectionReason
Handler:57   target == Cancelled  → project.Cancel(actor, request.Reason,  nowUtc)  → CancellationReason
          │
          ▼
Project.cs:208  Guard.Against.NullOrWhiteSpace(reason)   ← no length
Project.cs:237  var trimmed = Normalize(reason)          ← no length
          │
          ▼
ProjectConfiguration:43,44   varchar(1000) × 2   →   22001   →   unhandled 500
```

`SetProjectPauseCommandValidator`, the sibling the review points at, does bound its reason —
`MaximumLength(1000).When(c => c.Reason is not null)` — and writes to `PauseReason`, the third column of
the same width.

The measured picture across SRM, which is what makes this the last of its kind:

| Column | Cap | Bounded by validation |
|---|---|---|
| Project.Title / Region / Description | 300 / 200 / 2000 | yes |
| Project.PauseReason | 1000 | yes, `SetProjectPause` |
| Project.RejectionReason | 1000 | **no** |
| Project.CancellationReason | 1000 | **no** |
| Project.Code | 40 | n/a — generated from a sequence, never accepted from a request |
| Campaign.Name / Description | 300 / 2000 | yes |
| Contact — all seven | — | yes, closed in `bound-contact-partner-string-lengths` |
| Partner — all twelve | — | yes, same change |
| SmartEnum columns | 20–30 | n/a — membership validation makes overflow unreachable |
| `jsonb` collections | none | n/a — no column to overflow; tracked separately |

## Goals / Non-Goals

**Goals:**

- Rejecting or cancelling with a long reason is a 400 naming the field, not a 500.
- The three reason columns stop carrying the number three times.

**Non-Goals:**

- Cleaning up the remaining duplicated literals across SRM. They are all bounded correctly on both
  sides; the number is merely typed twice. Cleanup without a bug, and it would bury this fix.
- A fitness test comparing EF column metadata against validator coverage. Discussed below.
- The still-absent global exception handler.

## Decisions

**A constant on `Project`, not a fourth literal.**
The one-line fix the review asks for would add another `1000` to a codebase that now has a published
requirement saying such numbers are declared once — in a PR that introduced that requirement. The
constant costs three more edited lines and leaves the three reasons agreeing by construction. It follows
what `align-catalogue-name-lengths` did for catalogue names and what `Partner.MaxWebsiteLength` did in
the previous change.

**One constant for all three reasons, not one per column.**
They are the same kind of value — free text explaining why a transition happened — and they share a
width for that reason rather than by accident. `Address` was given `MaxLineLength` covering Line1 and
Line2 on the same argument. If a reason later needs a different bound, splitting the constant is the
explicit act that records it.

**The rule carries no `When` on the target status.**
The existing `NotEmpty` is conditioned on the target being Rejected, because only rejection requires a
reason. Copying that condition onto the length rule would leave the cancellation path — where the reason
is optional but still stored — unbounded, which is the same bug in a narrower window. `MaximumLength`
already passes a null value, so the rule needs no condition at all.

The sibling `SetProjectPauseCommandValidator` spells this as
`MaximumLength(1000).When(c => c.Reason is not null)`; the `When` there is redundant for the same reason
and is not being copied.

**No fitness test, and the reason has changed since the last time this came up.**
Four instances of this class appeared in one review, which is a real argument for automation. But the
sweep above shows the current debt is zero — such a test would pass on the day it was written and only
ever guard against a future column. The version worth building is cruder than the one considered
earlier: not introspecting `IValidatorDescriptor`, but asserting that the set of capped string columns in
the SRM model matches a reviewed allowlist, so adding a column forces a deliberate line. That is a small
change of its own, and it should be decided on its merits rather than smuggled in behind a one-line fix.

## Risks / Trade-offs

- **The `When` is dropped and some caller depended on an unbounded null path** → `MaximumLength` treats
  null as valid, so behaviour for a null reason is unchanged. The boundary tests cover a null reason on
  the cancellation path explicitly.
- **A stored reason already exceeds 1000 and the aggregate now rejects it on read** → It cannot: the
  columns have always been `varchar(1000)`, and nothing in this change guards on read anyway. Only the
  write surface is touched.
- **The pause validator's behaviour changes while being edited for cosmetic reasons** → The only change
  there is the literal becoming a constant of the same value. Its own tests, if any, should stay green
  untouched; task 4.4 runs them.
- **Rejecting or cancelling starts failing for a client that sends long reasons** → Those calls fail with
  a 500 today and write nothing. The change makes an existing failure legible.

## Migration Plan

None. The constant equals the value the three columns already carry. Verified in task 4.2, not assumed.

## Open Questions

- Whether the allowlist fitness test described above is worth its own change. The answer depends on how
  often new capped columns land, which this PR is a bad sample of.
