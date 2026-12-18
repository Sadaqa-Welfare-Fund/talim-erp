# Identity module — design decisions

Every design decision taken across the fifteen changes, grouped by what it governs rather than by which change made
it. Each carries its source change in brackets. Where an alternative was considered and refused, it is recorded —
that is usually the part worth keeping.

---

## 1. Identity model

### The local UUID is the key; the IdP subject is a boundary concern  `[add-user-role-assignment]`

`UserRole` pairs a local user UUID with a local role id. `UserId` is never the external subject: assignment
endpoints receive the local id on the route, so no resolver hop is needed. This follows ADR-0005.

**Rejected — a `Roles` collection on the `User` aggregate.** `User` is a directory mirror maintained by
`KeycloakUserSyncJob`; folding assignment into it couples app-owned authorization to the sync lifecycle and muddies
the mirror. A standalone assignment aggregate keeps the two independent, and matches how `RolePermission` is a
standalone link rather than a collection on `Role`.

### FK on `RoleId`, none on `UserId`  `[add-user-role-assignment]`

`RoleId` gets a real foreign key — roles are same-module, same `DbContext`. `UserId` gets an index but no hard
constraint, so assignment stays decoupled from the mirror's row lifecycle and does not fail on a not-yet-mirrored
user. Existence is validated at the handler, not the schema.

**Deferred — a hard FK to `Users`.** Reasonable, but the mirror job owns row lifecycle including deactivation, and a
hard FK would couple revoke and cleanup semantics that were not yet specified.

### Assign is idempotent, revoke is a no-op, uniqueness lives in the store  `[add-user-role-assignment]`

A unique index on `(UserId, RoleId)`. `AssignUserRole` reads first and returns success without staging a duplicate;
the index is the backstop against a concurrent insert. `RevokeUserRole` returns success when the pair is absent.

**Rejected — rely on the index alone and let a duplicate throw.** The read-first path gives clean idempotent
semantics and matches the existing handler style; the index still guards the race.

---

## 2. Authorization resolution

### Permissions come from a per-request fresh query, not a cache  `[authz-from-db-user-roles]`

The resolver reads the user's role keys once per request — already memoized per request — with a single indexed
query. Assignment changes propagate instantly because there is nothing to invalidate, which means the assign and
revoke handlers need no cache coupling at all.

**Rejected — a per-user cache mirroring sadaqa's `CachedModuleGrantResolver`,** which is the ADR's literal wording.
It adds a second cache, per-user Redis eviction and invalidation hooks, to save one indexed query on a path that is
already memoized per request. The ADR's *intent* — assignment changes propagate without re-login — is satisfied
better by the always-fresh query. Revisit only if the query is measured hot.

### The resolver derives the local id itself  `[authz-from-db-user-roles]`

`CurrentUserPermissions` reads the subject claim directly and resolves it, rather than depending on
`ICurrentUserContext`.

This is not a style preference — it is lock-out avoidance. `ICurrentUserContext` is populated by
`CurrentUserResolutionMiddleware`, which runs **after** `UseAuthorization()`. Depending on it would resolve `null`
at authorization time and deny everyone.

**Rejected — reorder the pipeline** so the middleware runs first. A broad change with audit and idempotency
implications, riskier than keeping resolution local to the one component that needs it at authorization time.

### Fail-closed, in four situations  `[authz-from-db-user-roles, honor-user-active-state]`

An empty permission set — never an exception — when there is no `HttpContext` or subject, when the subject is not
mirrored, when the user holds no `UserRole`, and when the mirrored user is inactive. This is ADR-0009's bounded
no-access window for a freshly-logged-in, not-yet-provisioned user.

### Resolve the `User`, not just the id  `[honor-user-active-state]`

The resolver swapped `IUserExternalIdResolver.GetLocalIdByExternalIdAsync` (returns `Guid?`) for
`IUserRepository.GetByExternalIdAsync` (returns the `User`). One query yields both the id for the role lookup and
the active flag. `CurrentUserPermissions` lives inside the Identity module, so depending on the module's repository
is in-bounds rather than a cross-module seam.

**Rejected — a second lookup for `IsActive`.** Two queries for one decision.
**Rejected — making `GetLocalIdByExternalIdAsync` return null for inactive users.** It is a shared seam and audit
stamping wants the id regardless of active state; changing its semantics would have effects outside authorization.

The guard sits before the role lookup, so an inactive user memoizes the empty set once.

### The Keycloak role mirror is deleted, the role client is kept  `[authz-from-db-user-roles]`

`RoleSyncJob` and its Quartz registration go. `KeycloakRoleClient` stays — `KeycloakDirectoryClient` instantiates it
directly for realm-role assign, revoke and read, which remain on the directory contract. Only its
`GetAllRealmRolesAsync` became dead. After this, in-app `CreateRole` is the only role writer.

---

## 3. Bootstrap and lock-out avoidance

### A startup task, not a Quartz job  `[seed-access-admin]`

`SeedAccessAdminTask` is a scoped service invoked once from the gateway's `Program.cs`, after the authorization
catalog reconcile, wrapped in a non-fatal try/catch. Seeding is a boot-time invariant, not a recurring
reconciliation, and the bootstrap role is created by the reconcile step immediately before — so ordering is
guaranteed in-process.

**Rejected — folding it into `AuthorizationBootstrapper`.** That owns role→permission (a catalog concern); seeding a
user→role is a different concern with different dependencies. Keep them separate and sequenced.

### Grant the configured bootstrap role, not a hardcoded "Admin"  `[seed-access-admin]`

The task reads `Authorization:BootstrapAdminRole`, looks it up, and assigns it — reusing the role the reconcile step
already created and permission-mapped. A missing role logs a warning and returns; it never throws.

**Rejected — creating a dedicated "Admin" role.** Duplicates the bootstrap role and splits the admin definition
across two places.

### The subject path provisions a user row; the email path does not  `[seed-access-admin]`

Given a `sub`, the task creates a placeholder `User` row if absent so the grant has something to attach to — this is
the fresh-deploy bootstrap and the developer path with no Keycloak. Given only an email, it grants if the user is
already mirrored and otherwise warns and skips: without a `sub` there is no stable external id, and a created row
would orphan when the real user later syncs under a different id.

sadaqa resolves the sub by email through its directory client. sadaqa's client had no email→sub method and the dev
admin API was returning 401 at the time, so that path was deliberately dropped.

---

## 4. The mirror

### Detect became upsert  `[mirror-keycloak-users]`

The job enumerates every Keycloak user and upserts: create a `User` for an unseen subject, `UpdateFromSync` an
existing one — username, email, names and **active state**.

**Rejected — keeping orphan detection alongside the upsert.** Upsert makes orphans impossible, so the detection
would record nothing and its health check would be permanently green. The table, entity, configuration, DbSet and
`identity-orphans` health check were removed and a migration dropped the table.

`IdentitySyncHistory.OrphanCount` was left in the schema, no longer written — removing it is a cosmetic follow-up
not worth a second migration.

### No baseline grant  `[mirror-keycloak-users]`

sadaqa auto-issues `SelfService:Admin` to every active user so its `CanAccess` gate — which requires at least one
grant — passes and the user can reach `/me`. sadaqa's `/me` is authentication-only with no such gate, so a mirrored
user with no role already reaches it with an empty permission set.

Copying the baseline would contradict ADR-0009's fail-closed choice and grant everyone a role for no reason.

### The insert race is benign  `[mirror-keycloak-users]`

Under multi-replica scheduling two nodes can enumerate and insert the same new user. The unique index on
`Users.ExternalId` makes the loser's insert a `DbUpdateException` that the job treats as a no-op — the row now
exists, and the next cycle upserts it.

---

## 5. `/me`

### Identity is token-first; authorization is DB-backed  `[add-identity-me, me-profile-from-token]`

The profile fields — username, email, given and family name, display name — are read from the JWT claims
unconditionally. The mirror supplies only what the token cannot: the canonical local id, the active state, and the
id for the role lookup.

The token is the fresher, always-present source for a self-read, and the mirror may be a thin seed placeholder or
unenriched while the directory sync is unavailable.

**Rejected — a per-field merge** preferring the mirror and falling back to the token. More code for no benefit;
once the mirror is enriched both sources agree anyway.

`permissions` and `roles`, by contrast, are resolved from the database and are fail-closed. An earlier pre-C2 draft
assembled permissions token-first from realm-role claims; C2 moved the source of a user's roles to the database, so
that part was superseded. Identity stays token-first; authorization does not.

### Authentication only, self-scoped  `[add-identity-me]`

`/me` requires authentication but no permission and no role — every authenticated user reads their own profile. It
is not gated like `GET /users/{externalId}`, which reads *another* user. There is nothing to authorize beyond
"is logged in", and a user is never blocked from reading their own possibly-empty access.

### Assembled at the endpoint  `[add-identity-me]`

`/me` mixes HTTP concerns — claims, a permissions service that reads `HttpContext` — with a mediator query. Rather
than invent a domain query needing `IHttpContextAccessor`, the endpoint composes the three sources itself. `/me` is
inherently an HTTP-shaped self-read, so composition at the endpoint is the honest home. Permissions come back
sorted, for a stable payload.

---

## 6. Permission catalog and gates

### Reuse `authz.read`; do not add `identity.read`  `[gate-user-endpoints-on-authz]`

sadaqa's catalog is intentionally minimal. Reading the user directory is part of reading the access model — the same
gate already used by list-roles, list-permissions and list-user-roles.

**Deferred — sadaqa-style granular identity permissions.** No product need to separate "read users" from "read the
authz model"; revisit if directory access must be granted independently of authz administration.

### Keys are immutable; update is description-only  `[complete-authz-catalog-crud]`

A key is the stable identity referenced by the permission map, assignments, `RolePermission` and code gates.
Renaming ripples through the cache and any hardcoded reference. Description edits are cosmetic and do not bump the
authz map version.

### Role delete blocks two cases  `[complete-authz-catalog-crud]`

The configured bootstrap role is refused outright — deleting it strips the seed admin and risks lock-out. A role
with any assignment is refused as a conflict, because the `UserRole → Role` FK cascades: a raw delete would remove
assignments **without an audit entry**, bypassing the audited revoke handler. Forcing revoke-first keeps the log
complete.

**Rejected — allowing the cascade.** A silent, unaudited mass-revoke.

### System permissions cannot be edited  `[complete-authz-catalog-crud]`

A system permission's description is seeded from the code manifest by the reconciler on boot, so an edit would be
overwritten on next start. Refusing is honest.

---

## 7. Audit

### An append-only entry, not a soft-deleted assignment  `[add-user-role-audit-log]`

`UserRoleAuditEntry` records the target user, the role (id plus a key snapshot), the action, the acting admin and
the time. Written, never mutated.

**Rejected — making `UserRole` soft-deleted** the way sadaqa does. That changes the idempotency and unique-index
semantics established in C1 and turns a thin link into a stateful aggregate. The append-only log is additive and
leaves C1 intact — and matches sadaqa's existing activity-log convention for partner, campaign and contact.

### Only real changes are logged, inside the transaction  `[add-user-role-audit-log]`

The handlers already branch on real change — assign returns early when the pair exists, revoke when it is absent.
The audit append goes on the mutating branch only. Both handlers are transactional, so the audit row commits
atomically with the assignment: no orphan history, no lost history.

### The role key is snapshotted  `[add-user-role-audit-log]`

Stored alongside the role id so history stays readable if a role is later renamed or removed, and so display needs
no join.

---

## 8. Provisioning

### One command, two endpoints  `[add-create-user]`

The standard create and the temporary-password variant differ only in which directory method is called, so they
share one command, one handler and one validator, with a single branch.

**Rejected — one endpoint with an optional `temporaryPassword` field.** Swagger is the contract the frontend reads;
a password property on the production route invites misuse and erases the distinction.
**Rejected — two full slices.** Duplicating the mirror write, idempotency check and mapping to swap one line.

### The flag is enforced at the endpoint, and answers 404  `[add-create-user]`

`Identity:Provisioning:AllowTemporaryPassword` defaults to `false`. Disabled, the endpoint answers `404` — not
`403`, which would confirm the route exists. The handler stays free of transport and configuration concerns.

**Rejected — filtering the endpoint out at registration.** A registration-time filter is invisible after boot and
harder to assert in a test; an options flag is inspectable and testable. The permission gate applies on top either
way.

### Directory signatures stay; failures become typed  `[add-create-user]`

`CreateUserAsync` keeps returning `Task<string>` and keeps signalling failure by throwing — sadaqa's
`Result<string?>` shape was not adopted. What changed is the exception: `EnsureSuccessStatusCode()` discards the
Keycloak response body, making "email already exists" indistinguishable from a genuine fault. The client now throws
`KeycloakAdminException(Status, Body)`, following the module's existing `IdentityServerUnreachableException` idiom.

### The provider's error body is logged, never returned  `[add-create-user]`

`ErrorHandlingMiddleware` deliberately redacts exception detail outside Development because upstream messages can
carry secrets. A `Result` message would bypass that redaction — so the conflict message is our own text and the raw
body goes to the structured log.

### Keycloak first, then the local row, with no compensation  `[add-create-user]`

The subject is the mirror's key, so the directory call must come first — and it happens outside the transaction
boundary, because an external HTTP call must not be held across a database transaction.

If the local transaction then fails the Keycloak user is orphaned, and that is left uncompensated: the sync job
upserts by external id on its cron and adopts the row, converging on exactly the state a failed second step would
have produced — a mirrored user with no role. A compensating delete exists and was refused: a best-effort failure
path to remove a state the system already heals.

The reverse order is rejected outright — a local row created before the directory call has no subject, and nothing
can repair it.

### Create grants no access  `[add-create-user]`

A created user holds no role and therefore no permission; access is a second, idempotent call.

**Rejected for now — folding `roleKeys[]` into create.** Three reasons, in order of weight:

1. It cannot reuse the assign handler. `TransactionBehavior` commits when its handler returns, so a nested
   `mediator.Send(AssignUserRoleCommand)` inside a transactional create would see the outer handler's staged rows in
   the dirty context and commit them early. One-step therefore means duplicating or extracting the role lookup,
   idempotency check and audit write — a design decision of its own.
2. It does not remove the partial state, it relocates it. A failure after the Keycloak create leaves an orphan the
   sync later adopts as a roleless user — the same end state, reached later and less visibly.
3. The two-step partial state is safe by construction (fail-closed) and the second call is idempotent, so recovery
   is a retry rather than a repair.

`roleKeys[]` stays additive and non-breaking if it is wanted later. Removing it would not be.

### `201 Created`, diverging from sadaqa's `200 OK`  `[add-create-user]`

`CreateRoleEndpoint` in the same module already returns `Created` from a handler that returns `Ok`, and the
transaction behaviour already treats `Ok`/`Created`/`NoContent` as success. Coherence with the codebase won over
fidelity to the reference implementation.

The `Location` points at the read route, keyed by external id, while the roles route takes the local Guid — which
is why the response body carries both.

### A validator, which the reference implementation does not have  `[add-create-user]`

`AGENTS.md` requires Command + Handler + Validator per feature folder. Validation stays stateless: email format and
required fields, and a minimum password length only when one is present. Password policy itself belongs to Keycloak.

### `emailVerified: false`, faithful  `[add-create-user]`

The payload matches the reference byte for byte. With `Trust Email` enabled on the Google identity provider the
local flag does not obstruct account linking, so there was no reason to invent a `true`.

### `RequestedBy` dropped  `[add-create-user]`

sadaqa's command carries an actor computed at the endpoint and never read by the handler. Not replicated. Should
creation need an audit trail, it should follow the `UserRoleAuditEntry` pattern rather than an unused field.

---

## 9. The cross-module seam

### A new one-method interface, not a widened existing one  `[validate-manager-user]`

`SharedKernel/Identity/` already held the pattern: `IUserExternalIdResolver`, implemented by `UserLookupService`,
consumed by the Notifications module, with an architecture test asserting that this is the only legal route between
modules. A third registration of the same class completes the picture with no new project reference.

`IUserDirectory` is separate rather than a method on `IUserExternalIdResolver` because that interface is about
translating between local and external ids and its documentation says so. "Is this user active?" is a different
question, and a one-method interface is cheaper than a widened one whose name stops describing it.

**Rejected — moving `IUserLookupService` into `ApiContracts`,** which is sadaqa's placement. It carries five
methods, four of no interest outside Identity, and moving it churns a file the change does not otherwise need.

### Active, not merely present  `[validate-manager-user]`

`IsActiveUserAsync`, not `ExistsAsync`. `User.IsActive` is already the flag access checks gate on, and assigning a
deactivated user as manager is exactly the mistake worth catching. Same cost — one lookup by primary key.

### Write-time only, and that is a real limit  `[validate-manager-user]`

The check runs when a manager is set and says nothing afterwards: a manager deactivated later leaves existing rows
pointing at an inactive user, and nothing detects it. Rows already holding an invalid manager are not repaired.

Accepted rather than overlooked. Continuous enforcement needs a reconciliation job or resolution on read; adding
either would widen a change whose whole point was to be small.

### The check lives in the handler, not the validator  `[validate-manager-user]`

`AGENTS.md` scopes FluentValidation to stateless rules. Existence is a lookup, so it belongs where the handler's
other five lookups already are — and returning an invalid result naming the field makes it indistinguishable, from
the caller's side, from the checks around it.

---

## 10. Operational decisions

### The manual sync trigger fires and returns  `[add-manual-user-sync-trigger]`

The handler resolves the Quartz scheduler and triggers the job. `[DisallowConcurrentExecution]` means a trigger
during an in-flight run is coalesced, and the job records its own history and issues — so the endpoint needs no
result plumbing beyond "accepted".

**Rejected — running the sync logic inline.** Duplicates the job's scope, history and retry machinery, and loses the
concurrency serialization.

Gated on `authz.manage`: triggering a directory sync is an access-administration operation. sadaqa used a
module-scoped `identity:operate`; sadaqa's flat catalog gates admin actions on `authz.manage`.

### The user list filters before paging  `[add-user-list-filters]`

Search, role and include-inactive combine with AND and are applied before paging, so the total count reflects the
filtered set. `search` covers username, email, first and last name — not the computed display name.
`includeInactive` defaults to false, preserving the previous active-only behaviour.

### Roles on the user list are batched  `[include-roles-in-user-list]`

One query resolves the role keys for every user on the page, never one per row. The single-user read does the same
work with one lookup so the shared response shape stays consistent.

---

## Known limits, carried forward

Recorded here because they were accepted decisions, not oversights:

| Limit | Where it came from |
|---|---|
| A user deleted in Keycloak is never deactivated locally — the upsert only touches subjects Keycloak returns | `mirror-keycloak-users` |
| A disabled Keycloak user keeps access until the next sync cycle | `mirror-keycloak-users` |
| A manager deactivated after assignment leaves stale references, undetected | `validate-manager-user` |
| `IdentitySyncIssues` is written but nothing reads it — no endpoint, no health check surfaces the cause of a failure | `mirror-keycloak-users` |
| `IdentitySyncHistory.OrphanCount` is a dead column | `mirror-keycloak-users` |
| A created user cannot sign in until federated identity is configured, and holds no role until an admin assigns one | `add-create-user` |
| `GET /api/identity/users` requires `authz.manage`-level access, so a people-picker cannot be built for non-admins | `gate-user-endpoints-on-authz`, noted again in `validate-manager-user` |
