## Why

The SRM Partner endpoints map a failed `Invalid` result with `result.ToProblem(StatusCodes.Status400BadRequest)`, which collapses every field `ValidationError` into a single `Detail` string. Clients expect the RFC7807 `ValidationProblemDetails` shape — a per-field `errors` dictionary — which the SharedKernel already produces via `result.ToValidationProblem()` (and which sadaqa's endpoints already use). This change adopts that shape for the SRM endpoints. It applies point 1 of the reviewer's suggestion; point 2 (centralizing via `ExecuteFailureAsync`) is intentionally not taken, because it would drop the typed `Results<...>` union the SRM endpoints rely on for OpenAPI documentation and compile-time result-shape checking.

## What Changes

- In `CreatePartnerEndpoint` and `ListPartnersEndpoint`, map `ResultStatus.Invalid` with `result.ToValidationProblem()` instead of `result.ToProblem(StatusCodes.Status400BadRequest)`, so a 400 carries the per-field `errors` dictionary.
- Add `ValidationProblem` to each affected endpoint's `Results<...>` union so the typed contract stays accurate.
- Keep the per-endpoint `ResultStatus` switch and the typed `Results<...>` union (do **not** adopt `ExecuteFailureAsync`) — decision recorded in design.md.
- `GetPartnerEndpoint` is unaffected (it has no `Invalid` branch — only `NotFound`).

Not breaking in capability terms: a 400 is still a 400; only its body becomes the standard `ValidationProblemDetails` shape.

## Capabilities

### New Capabilities
- `api-error-contract`: the SRM endpoint error contract — failures return RFC7807 ProblemDetails; validation failures (`Invalid`) return a `ValidationProblem` with a per-field `errors` dictionary; endpoints keep the FastEndpoints typed `Results<...>` union (the centralized `ExecuteFailureAsync` helper is intentionally not used).

### Modified Capabilities
<!-- None. partner-management scenarios already state a 400 with a validation error on the field; this change only refines the response body shape, not the requirement. -->

## Impact

- **Module `Talim.Erp.Srm`**: `CreatePartnerEndpoint`, `ListPartnersEndpoint` — `Invalid` branch and `Results<...>` union updated. `GetPartnerEndpoint` unchanged.
- **No new dependencies**: `ToValidationProblem` already exists in `Talim.Erp.Web.ArdalisResultHttpExtensions`.
- **Clients**: a 400 now returns `{ "errors": { "<field>": ["..."] } }` instead of a single joined `detail` string.
- **Tests**: an endpoint/handler test asserting a 400 with a multi-field `errors` dictionary.
- **Follow-up (out of scope)**: apply the same `ToValidationProblem` fix to Identity endpoints, which currently share the collapse.
