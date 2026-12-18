# 0009 — App-authoritative user→role assignment over federated identity

- Status: Accepted (C1–C4 implemented; see *Amendments* for the one clause the implementation revised)
- Date: 2026-07-20
- Supersedes: parts of [0008](0008-in-app-permission-based-authorization.md) (the "Keycloak is the source of role
  *assignment*; the app never stores user→role" clause and the `RoleSyncJob`).
- Keeps: [0005](0005-local-uuid-canonical-identity.md) (local UUID is canonical) and the rest of 0008 — the
  permission catalog, the role→permission map, the cache/version, and the two enforcement layers.

## Context

ADR-0008 chose a **hybrid** model: Keycloak is the source of role *assignment* (realm roles carried in the JWT →
`ClaimTypes.Role`), and the app owns only the permission catalog and the role→permission mapping. `Role` rows are
mirrored from Keycloak by a `RoleSyncJob`. It optimises for "Keycloak is the IAM authority; the app adds only
permission semantics."

The product requirement has changed: **the app is the access-control plane.** Access administration (which user
holds which role) must happen inside the app, by app admins, without touching the Keycloak console. Under that
goal the hybrid clause breaks:

- **Assignment lives in the wrong place.** ADR-0008 says the app never stores user→role, so the app cannot be the
  authority on assignment — it can only read what Keycloak assigned.
- **Propagation is only half-solved.** ADR-0008's "changes need no re-login" holds for role→permission *mapping*
  changes (resolved server-side, cached), but **not** for user→role *assignment* changes — those ride in the JWT
  and wait for a token refresh. Moving assignment into the DB extends the same instant-propagation property to
  assignment.
- **The catalog is coupled to Keycloak admin connectivity.** `RoleSyncJob` short-circuits when the Keycloak admin
  API is not configured, so the app's role catalog is empty until the IdP link is set up (the observed dev
  symptom: `/authz/roles` returns only the bootstrap role).

Identity is unaffected and stays with the IdP: users sign in via Google (federated through Keycloak); Keycloak
provisions the account on first login; the local `Users` table is mirrored from the IdP by
`KeycloakUserSyncJob`. The app never creates users or manages passwords. The sibling `sadaqa_erp` project already
runs this DB-authoritative model end to end (`ModuleRoleAssignment`, `SeedAccessAdminTask`,
`CachedModuleGrantResolver`, `GetMyAccessEndpoint`), and is the reference for the parts below.

## Decision

Authorization is **fully app-owned**, keyed on the canonical local user UUID (ADR-0005). Keycloak is reduced to
**authentication and identity only** — it proves *who* the user is (the `sub` and profile claims); it no longer
supplies *what* the user may do.

- **user→role moves to the app.** A new `UserRole` assignment (user↔role, in the Identity DB) replaces the JWT
  realm roles as the source of a user's roles. Assign/revoke are app endpoints (`srm`-style
  `POST`/`DELETE /api/identity/users/{id}/roles`). Roles are **created in the app** (`CreateRole`), no longer
  mirrored from Keycloak — `RoleSyncJob` is removed and `ClaimTypes.Role` is no longer read for authorization.
- **role→permission is unchanged.** The permission catalog (module `IModulePermissionManifest` + reconciler), the
  `RolePermissions` map, `AuthzMapVersion`, the in-memory cache with Redis pub-sub eviction, and the two
  enforcement layers (`[HasPermission]` / `PermissionAuthorizationHandler` + `IResourceAuthorizer`) all stay. The
  app keeps `role → permissions`; only the *source of a user's roles* changes.
- **Resolution.** `ICurrentUserPermissions` is rewired: `sub → LocalUserId` (ADR-0005) → the user's `UserRole`
  rows → the cached role→permission map → the effective permission set. The per-user role lookup is **not**
  cached: it is a fresh indexed query per request, memoized only for the duration of that request. This grants
  the same "no re-login" property to assignment that ADR-0008 gave to mapping — instant propagation with nothing
  to invalidate, so the assign/revoke handlers carry no cache coupling. Note this is the one clause where the
  implementation departs from the ADR as originally drafted; see *Amendments* below.
- **Bootstrap by subject.** A startup `SeedAccessAdminTask` (config `Access:SeedAdminSubject` / `SeedAdminEmails`,
  after `sadaqa_erp`) ensures a seed admin holds the admin role. The **subject path provisions a minimal `User`
  row when the `sub` is known**, so a fresh deployment has an administrator *before* the first directory sync —
  resolving the chicken-and-egg (no one can assign roles without already holding `authz.manage`). Idempotent;
  never blocks boot.
- **Regular provisioning accepts the lag (fail-closed).** A regular user is not mirrored until `KeycloakUserSyncJob`
  runs, so between first login and the mirror they resolve to **no roles → no permissions** (fail-closed, not an
  error). This is acceptable because a new user has no access until an admin assigns a role anyway, and assignment
  requires the mirrored `User` row; we do **not** add just-in-time on-login provisioning for regular users (same
  choice as `sadaqa_erp`). Only the seed admin is provisioned just-in-time, by `sub`.
- **`GET /api/identity/me`** returns identity (from the token, mirror-enriched) plus the effective permissions
  (now from the DB, not the token). This is the previously-drafted `/me`, with its permission source updated.

The models we deliberately do **not** copy from `sadaqa_erp`: its `(module, role)` grant granularity (we keep
`role → permission` with the permission catalog), its keying on the external `sub` (we key on the local UUID per
ADR-0005), and its in-app user creation (identity stays the IdP's job — no in-app invite).

## Consequences

- **One place to administer access — the app.** Admins create roles, map permissions, and assign roles to users
  without opening the Keycloak console. Keycloak becomes a pure OIDC broker to Google.
- **Assignment changes propagate without re-login**, closing the half-gap in ADR-0008; the authz catalog no longer
  depends on Keycloak admin-API connectivity.
- **`CurrentUserPermissions` becomes the single authorization source for every endpoint.** Switching it from
  token roles to DB user-roles is a global change: any user without a `UserRole` loses access. `SeedAccessAdminTask`
  (seed admin by `sub`) must ship **with or before** that switch, or the deployment locks itself out. Sequence:
  add the `UserRole` structure → seed admin → flip the resolver.
- **First login has a bounded no-access window** for regular users (until the sync mirrors them), by design; the
  seed admin is exempt (JIT by `sub`).
- **Identity is untouched.** ADR-0005 stands; the mirror job and audit stamping keep using the local UUID. There is
  still no in-app user creation.
- **A new arch-fitness expectation:** `ClaimTypes.Role` must no longer feed authorization (the fitness suite should
  assert the resolver reads `UserRole`, not the role claim), and `RoleSyncJob` and its tests are deleted.
- Deferred, unchanged from 0008: per-user permission overrides, an authz-change audit view. A role-template feature
  (bulk-apply a permission set, as `sadaqa_erp`'s `ApplyModuleRoleTemplate`) is a possible future add, out of scope
  here.

## Rollout (informative — not part of the decision)

Sequenced small changes: **C1** `add-user-role-assignment` (UserRole aggregate + table + migration; `CreateRole`,
assign/revoke endpoints) → **C3** `seed-access-admin` (`SeedAccessAdminTask` by `sub`/email) → **C2**
`authz-from-db-user-roles` (rewire `ICurrentUserPermissions`; remove `RoleSyncJob` and the `ClaimTypes.Role`
dependency) → **C4** `add-identity-me` (permissions from the DB). C3 must precede C2.

## Amendments

**2026-07-28 — no per-user role-lookup cache (C2).** As drafted, the *Resolution* bullet said the per-user role
lookup is cached (mirroring `sadaqa_erp`'s `CachedModuleGrantResolver`) and that an assignment mutation invalidates
that user's entry. C2 (`authz-from-db-user-roles`) deliberately shipped a fresh per-request query instead, and the
bullet above now records that. Rationale (design notes, *"Per-request fresh DB query, no per-user cache"*): a second
cache plus per-user eviction and invalidation hooks in the assign/revoke handlers buys one indexed query on a path
that is already memoized per request, and the ADR's actual intent — assignment changes propagate without re-login —
is satisfied *better* by an always-fresh read. Revisit only if the query is measured hot.

Scope of this amendment: **only** the per-user role lookup. The role→permission map cache described elsewhere in
this ADR — `PermissionMapCache`, `AuthzMapVersion`, in-memory with Redis pub-sub eviction, evicted post-commit via
`IPostCommitActions` + `IAuthzCacheInvalidator` by the catalog/mapping mutations — shipped exactly as recorded.
Anyone tracing permission behaviour will find invalidation logic for the map, and none for the per-user lookup.

The same bullet no longer attributes `sub → LocalUserId` to `ICurrentUserContext`: `CurrentUserPermissions` resolves
the local id itself from the HTTP principal, because `CurrentUserResolutionMiddleware` runs *after*
`UseAuthorization()` and depending on it would resolve null at authorization time and deny everyone.
