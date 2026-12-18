# Identity module — what shipped

What each change actually delivered, so the record maps to the code. Task-level detail lived in the OpenSpec
directory and is not reproduced; this is the summary that survives it.

All fifteen are implemented and in `main`.

---

## C1 — `add-user-role-assignment`

**Domain** `UserRole` (thin link, `AuditableEntity, IAggregateRoot`) under `Domain/Aggregates/Authorization/`.
**Persistence** `authz_user_roles` + migration; unique index on `(UserId, RoleId)`; FK on `RoleId` only.
**Repository** `IUserRoleRepository` — `GetAsync`, `AddAsync`, `RemoveAsync`, `ListByUserIdAsync`.
**Application** `AssignUserRole`, `RevokeUserRole`, `ListUserRoles`, `CreateRole` — commands, handlers, validators.
**Api** `POST /api/identity/authz/roles`, `POST|DELETE /api/identity/users/{id}/roles[/{roleId}]`,
`GET /api/identity/users/{id}/roles` — all gated `authz.manage`.

No behavioural effect on access. That is C2.

## C3 — `seed-access-admin`

**Infrastructure** `SeedAccessAdminTask` (scoped service), `AccessSeedOptions` bound from `Access`.
**Wiring** invoked once from the gateway's `Program.cs` after the authorization catalog reconcile, in a non-fatal
try/catch. `Access__SeedAdminSubject` passed through by AppHost.
**Behaviour** ensures the configured subject (or a mirrored email) holds `Authorization:BootstrapAdminRole`;
provisions a placeholder `User` row on the subject path only.

## C2 — `authz-from-db-user-roles`

**Modified** `CurrentUserPermissions` resolves the subject itself and reads `UserRole`, not `ClaimTypes.Role`.
**Repository** `IUserRoleRepository.ListRoleKeysByUserIdAsync` — indexed join to `authz_roles`.
**Removed** `RoleSyncJob`, its tests, its Quartz registration, and the `AddHttpClient<KeycloakRoleClient>`
typed-client registration. `KeycloakRoleClient` itself kept.

The global authorization behaviour change. Safe only because C3 was already deployed.

## `honor-user-active-state`

**Modified** `CurrentUserPermissions` depends on `IUserRepository.GetByExternalIdAsync` instead of the id-only
resolver, and returns an empty set when the user is missing **or** inactive.
No domain, persistence or migration.

## `mirror-keycloak-users`

**Modified** `KeycloakUserSyncJob` — enumerate then `UpsertUsersAsync`; the `IsAdminConfigured` skip, history and
issue recording, and retry classification unchanged.
**Removed** `IdentityOrphanUser`, its configuration and health check, the DbSet, and the `identity-orphans`
registration. Migration `DropIdentityOrphanUsers`.

## `add-identity-me`

**Api** `GetMeEndpoint` — `GET /api/identity/me`, authentication only.
**Contract** `MeResponse` in `ApiContracts.Identity.Responses` — id, externalId, username, email, first/last,
displayName, isActive, roles, permissions.

## `me-profile-from-token`

**Modified** `GetMeEndpoint` reads the profile fields from claims unconditionally; the mirror supplies only `id`,
`isActive` and the id used for the role lookup.

## `gate-user-endpoints-on-authz`

**Modified** `ListUsersEndpoint` and `GetUserEndpoint` gated on `authz.read`.

## `complete-authz-catalog-crud`

**Domain** `Role.Update`, `Permission.Update` — description only.
**Application** `UpdateRole`, `DeleteRole`, `UpdatePermission` commands and handlers, with the bootstrap-role,
assigned-role and system-permission guards.
**Api** the matching endpoints under `/api/identity/authz`.

## `add-user-role-audit-log`

**Domain** `UserRoleAuditEntry` — append-only, with the role-key snapshot and nullable actor.
**Persistence** `authz_user_role_audit` + migration, indexed on `UserId`.
**Modified** the assign and revoke handlers append on the mutating branch only, inside the transaction.
**Api** `GET /api/identity/users/{id}/roles/history`, gated `authz.read`.

## `include-roles-in-user-list`

**Modified** `UserResponse` gains `roles: string[]`; the list populates it with one batched query for the page, the
single read with one lookup.

## `add-user-list-filters`

**Modified** `GET /api/identity/users` accepts `search`, `role` and `includeInactive`, combined with AND and applied
before paging. `IUserRepository.ListPagedAsync` carries the filters.

## `add-manual-user-sync-trigger`

**Application** `TriggerUserSyncCommand` + handler over `ISchedulerFactory`.
**Api** `POST /api/identity/users/sync`, gated `authz.manage`, returns `204` on accept.

## `add-create-user`

**SharedKernel** `KeycloakAdminException(Status, Body)`.
**Infrastructure** `KeycloakDirectoryClient` creation paths throw it instead of `EnsureSuccessStatusCode()`;
`IdentityProvisioningOptions` bound from `Identity:Provisioning`; AppHost passes
`Identity__Provisioning__AllowTemporaryPassword`.
**Application** `CreateUserCommand(Email, DisplayName, TemporaryPassword?)` + handler + validator.
**Api** `POST /api/identity/users` and `POST /api/identity/users/with-password` — both `authz.manage`, both
`201 Created` with `Location`; the second answers `404` while the flag is off.
**Docs** `docs/API.md` and `keycloak/README.md` updated.

Interface signatures on `IExternalDirectoryClient` unchanged.

## `validate-manager-user`

**SharedKernel** `IUserDirectory.IsActiveUserAsync(Guid)` in `SharedKernel/Identity/`.
**Identity** `UserLookupService` implements it; registered in `IdentityModuleExtensions` alongside the two existing
registrations of the same class.
**SRM** `CreateProject`, `UpdateProject`, `CreateCampaign` and `UpdateCampaign` handlers reject a `managerUserId`
that does not name an active user, as a validation failure naming the field. Null stays valid and costs no query.

No contract change, no migration.

---

## Verification at the point of consolidation

Full solution build clean (warnings are errors), full test suite green:

```
Srm.Application.UnitTests            304
Srm.Domain.UnitTests                 261
Srm.Infrastructure.IntegrationTests   93   (Testcontainers, real Postgres, MigrateAsync)
Identity.Application.UnitTests       122
Identity.Infrastructure.Integration   37   (SQLite, EnsureCreated)
Identity.Domain.UnitTests             19
SharedKernel.UnitTests                69
Architecture.Tests                    42
Foundation.IntegrationTests            6
ApiGateway.UnitTests                  32
Notifications (3 projects)            72
                                   —————
                                    1057   0 failures
```

Worth knowing when reading this: the Identity integration tests run on **SQLite with `EnsureCreated`**, so no
Identity migration is exercised by any test. Only the SRM and Foundation suites apply real migrations against a
real Postgres. That asymmetry is why regenerating Identity migrations from the model would be risky — the seeded
authorization data and the `xmin` concurrency-token mapping are hand-written and nothing would catch their loss.
