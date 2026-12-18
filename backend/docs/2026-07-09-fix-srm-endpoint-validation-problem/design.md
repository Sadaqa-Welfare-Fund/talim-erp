## Context

SRM Partner endpoints map failures with a hand-rolled `ResultStatus` switch inside a FastEndpoints typed `Results<...>` union:

```csharp
return result.Status switch
{
    ResultStatus.Ok => TypedResults.Created(location, PartnerMappers.ToResponse(result.Value)),
    ResultStatus.Invalid => result.ToProblem(StatusCodes.Status400BadRequest), // collapses per-field errors
    _ => result.ToProblem(),
};
```

`ToProblem(400)` joins every `ValidationError.ErrorMessage` into a single `Detail` string, discarding the per-field `Identifier` the handler already sets (`nameof(request.X)`). The SharedKernel `Talim.Erp.Web.ArdalisResultHttpExtensions` exposes `ToValidationProblem()` (builds a `ValidationProblemDetails` with the per-field `errors` dictionary), `ToProblem(...)`, and `ExecuteFailureAsync(HttpContext)` (writes the mapped problem directly and centralizes the whole switch).

A code review suggested two things: (1) use `ToValidationProblem()` for `Invalid`; (2) centralize via `ExecuteFailureAsync`. The review is a suggestion, not a mandate. Repo state today: sadaqa's `CreateAssetEndpoint` uses `ToValidationProblem()` and does **not** centralize; sadaqa Notifications uses `ExecuteFailureAsync` (and does not use the typed union); sadaqa Identity + SRM hand-roll the switch with `ToProblem` (same collapse). Only Notifications uses `ExecuteFailureAsync`.

## Goals / Non-Goals

**Goals:**
- SRM `Invalid` results return a proper RFC7807 `ValidationProblem` with the per-field `errors` dictionary.
- Keep the typed `Results<...>` union accurate by adding `ValidationProblem`.
- Record why point 2 is not taken.

**Non-Goals:**
- Adopting `ExecuteFailureAsync` for SRM (point 2).
- Changing Identity endpoints (they share the collapse — separate follow-up).
- Changing `GetPartnerEndpoint` (no `Invalid` branch).

## Decisions

- **Point 1 — use `ToValidationProblem()` for `Invalid`.** In `CreatePartnerEndpoint` and `ListPartnersEndpoint`, replace `result.ToProblem(StatusCodes.Status400BadRequest)` with `result.ToValidationProblem()`, and add `ValidationProblem` to the `Results<...>` union. Matches sadaqa; the per-field data already exists on the result, `ToProblem` was just dropping it. Cheap, correct.
- **Point 2 — do NOT adopt `ExecuteFailureAsync`.** Keeping the per-endpoint switch inside the typed `Results<...>` union is a deliberate choice:
  - **OpenAPI documentation from the signature.** The typed union makes FastEndpoints publish the 201/400/404 shapes automatically. `ExecuteFailureAsync` returns `Task` and writes to `HttpContext`, so the error contract disappears from the signature and would have to be redocumented by hand.
  - **Compile-time result-shape checking.** The union forces each returned result to match a declared type; imperative `HttpContext` writes lose that guarantee.
  - **Consistency.** sadaqa does not centralize either (it hand-rolls `if Invalid → ToValidationProblem else ToProblem`); the only module using `ExecuteFailureAsync` (Notifications) does not use the typed union. Keeping the switch keeps SRM consistent with the typed-union style it already adopted.
  - The switch is 3–4 lines and self-documented by the union — not the pain the review targeted (the collapse was).
- **Scope.** `GetPartnerEndpoint` has only `Ok`/`NotFound`, no `Invalid`; left untouched.

## Risks / Trade-offs

- Keeping the per-endpoint switch means the small `ResultStatus` mapping is still repeated across endpoints → accepted; it is cheap, self-documenting via the union, and centralizing would cost the two benefits above.
- Response body shape for 400 changes (single `detail` → `errors` dictionary) → this is the intended, standards-compliant shape; clients parsing the old `detail` string must read `errors` instead. Documented in the proposal.

## Migration Plan

1. `CreatePartnerEndpoint`: add `ValidationProblem` to the `Results<...>` union; `Invalid => result.ToValidationProblem()`.
2. `ListPartnersEndpoint`: same.
3. Add/extend a test asserting a 400 with a multi-field `errors` dictionary from `POST /api/partners`.
4. Build clean + Partner test suite green.
5. Rollback: revert the `Invalid` branch to `ToProblem(400)` and drop `ValidationProblem` from the union — local, no contract migration.

## Open Questions

- Follow-up: apply the same `ToValidationProblem` fix to Identity endpoints (out of scope here).
