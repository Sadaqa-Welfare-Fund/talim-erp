## 1. Fix the Invalid mapping

- [x] 1.1 `CreatePartnerEndpoint`: add `ValidationProblem` to the `Results<...>` union and map `ResultStatus.Invalid => result.ToValidationProblem()`
- [x] 1.2 `ListPartnersEndpoint`: add `ValidationProblem` to the `Results<...>` union and map `ResultStatus.Invalid => result.ToValidationProblem()`
- [x] 1.3 Confirm `GetPartnerEndpoint` needs no change (no `Invalid` branch)

## 2. Tests + verification

- [x] 2.1 Add a test asserting `POST /api/partners` with two invalid fields returns `400` with an `errors` dictionary containing both field keys
- [x] 2.2 `dotnet build` the solution clean (0 warnings)
- [x] 2.3 Partner test suite green (domain + application + architecture)
- [x] 2.4 `openspec validate fix-srm-endpoint-validation-problem` without errors
