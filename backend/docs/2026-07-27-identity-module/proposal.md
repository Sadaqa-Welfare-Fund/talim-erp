# Identity module — why each change happened

The `## Why` of fifteen changes, grouped by the problem each was solving. Reading them in order shows a module
moving from "the JWT tells us what you may do" to "the app decides, and the app can provision".

---

## 1. Making the app the access-control plane (ADR-0009 rollout)

### C1 — `add-user-role-assignment`

ADR-0009 makes user→role assignment app-authoritative. Nothing in the app recorded an assignment: roles arrived
only as JWT claims mirrored from Keycloak, so granting access meant editing the realm. C1 introduces the record —
a `UserRole` aggregate plus the endpoints to assign, revoke and list — with **no behavioural effect**. Assignments
sit in the database until C2 consults them. Splitting the record from the flip is what makes the flip survivable.

It also adds in-app role creation, so the role catalog stops being sourced only from the external IdP.

### C3 — `seed-access-admin`

The moment the resolver reads `UserRole` (C2), **any user without one loses access — including the admin who would
assign roles**. This is the chicken-and-egg ADR-0009 calls out: nobody can grant `authz.manage` without already
holding it.

C3 ships the escape hatch *before* C2: a startup task guaranteeing a configured seed admin holds the bootstrap
role, keyed on the local user UUID, provisioning the `User` row when only the Keycloak `sub` is known.

C3 must land with or before C2, or the first deployment locks itself out. Shipping it early is free — until C2, the
seeded assignment sits in the database with no effect.

### C2 — `authz-from-db-user-roles`

The flip. `CurrentUserPermissions` resolves permissions from `UserRole` instead of `ClaimTypes.Role`, and the
Keycloak role mirror (`RoleSyncJob`) is retired. After C2, assigning or revoking a role through the C1 endpoints
actually changes access, with no re-login.

The highest-risk step in the module, and safe only because C3 shipped first.

---

## 2. Closing the gaps the flip exposed

### `honor-user-active-state`

Authorization resolved permissions from assignments but never checked whether the local `User` was active. A user
deactivated in Keycloak kept every permission their assignments granted.

Latent at the time — the `Users` table was only ever populated by the seed admin — but the *next* change would
mirror real Keycloak users, including deactivated ones, turning the gap into a live access leak. The guard shipped
**first**, so the mirror could not introduce it. Same discipline as C3-before-C2.

### `mirror-keycloak-users`

The `Users` table is the app's mirror of the identity provider, referenced by audit stamping, `UserRole`
assignments and `/me`. Nothing wrote a regular user into it: `KeycloakUserSyncJob` only *detected* Keycloak users
missing a local row and recorded them in `IdentityOrphanUsers` — it never created the row.

So a regular user logged in with a valid JWT, had no local mirror, resolved to no local id, and fail-closed to no
access. Forever. Only the seed admin, provisioned by `sub`, could act.

Every Keycloak user was permanently an orphan — which is why the orphan table and its health check were removed
along with the defect they were reporting.

---

## 3. Giving the frontend something to gate on

### `add-identity-me`

The frontend's access gate keys off a flat permission set (`srm:<resource>.<action>`), and there was no endpoint
returning one — so it ran a dev-only super-admin bypass. Every piece already existed and was computed per request:
the authenticated principal's claims, the effective permission set, the mirrored local `User`. What was missing was
the endpoint that assembles them.

### `me-profile-from-token`

`/me` read the profile from the mirror, so a user whose mirror row was a thin seed placeholder — or who had not
been synced yet — got a `/me` with holes in it, despite their token carrying the name and email. The token is the
fresher, always-present source for a self-read.

### `gate-user-endpoints-on-authz`

The user-directory reads were open to any authenticated caller while every other identity read was gated. Reading
who exists in the system is part of reading the access model.

---

## 4. Administration surface

### `complete-authz-catalog-crud`

Roles and permissions could be created and listed but not updated or deleted, so a typo in a description was
permanent and an unused role could not be retired. The gap is administrative, but the guards it needs are not:
deleting the bootstrap role would strip the seed admin, and deleting an assigned role would mass-revoke without an
audit trail.

### `add-user-role-audit-log`

`UserRole` was a thin, hard-deleted link — assign inserts, revoke deletes the row. So there was **no trace** of who
granted or revoked access, or when. The app is the access-control plane; an access change leaving no audit is a
gap ADR-0009 itself lists as deferred.

`sadaqa_erp` gets this free because its assignment is soft-deleted. sadaqa keeps `UserRole` thin and adds an
append-only log instead, matching its own activity-log convention.

### `include-roles-in-user-list`

The user-management screen shows a "Roles" column and the user endpoints returned none, so the frontend would issue
one request per row. Returning the role keys inline, batched, lets the list render in one call.

### `add-user-list-filters`

The user list was paginated but unfilterable — active-only, no search, no role filter. An admin screen needs to
find a user by name or email, filter by role, and optionally see deactivated ones.

### `add-manual-user-sync-trigger`

The mirror ran only on its cron. An admin who had just changed something in Keycloak had no way to pull it through
without waiting, and no way to test the sync path on demand.

---

## 5. Provisioning

### `add-create-user`

Users only ever reached the mirror by logging into Keycloak first and waiting for the sync to notice them. An admin
could not bring a person into the system ahead of their first login, so roles could not be granted in advance and a
new joiner's first session landed on a system that knew nothing about them.

A second motivation, honestly stated: a faithful create produces a user with **no credential** — real users will
sign in with Google once the realm's identity provider is configured. Until that federation exists there is no way
to obtain a working test account, which blocks exercising roles and permissions end to end. Hence the
configuration-gated temporary-password variant.

### `validate-manager-user`

`managerUserId` on projects and campaigns was the one reference nothing checked. `CreateProjectCommandHandler`
verified five ids and let the manager through; `CreateCampaignCommandHandler` set it with no check at all. A caller
could post any Guid and it persisted forever behind a column with no foreign key.

The reason it was skipped was written into the code and into the specs, and had **expired**:

> *"The manager id is deliberately NOT validated — the Identity module is not built, so there is no user table to
> check against; leaving it unchecked here is intentional, not an omission."*

Identity was built. `Users` was mirrored and, by then, written directly by `POST /api/identity/users`. The premise
was gone; the exception went with it.

---

## Impact summary

| Area | What changed across the fifteen |
|---|---|
| Domain | `UserRole`, `UserRoleAuditEntry`; `User` unchanged as a mirror |
| Persistence | `authz_user_roles`, `authz_user_role_audit`; `IdentityOrphanUsers` dropped |
| Authorization | Source of roles moved from JWT claims to `UserRole`; fail-closed on unmirrored, inactive, unassigned |
| Jobs | `KeycloakUserSyncJob` detect → upsert; `RoleSyncJob` deleted |
| API | `/me`, user CRUD reads, assign/revoke/history, role & permission CRUD, sync trigger, create-user ×2 |
| Cross-module | `IUserDirectory` in SharedKernel — the seam SRM uses to check a user reference |
| Config | `Authorization:BootstrapAdminRole`, `Access:SeedAdminSubject`, `Identity:Provisioning:AllowTemporaryPassword` |

# Identity module — consolidated record

Consolidates every OpenSpec change relating to the Identity module into one place, because the `openspec/`
directory is not versioned and the reasoning behind these decisions is worth keeping in the repository.

Fifteen changes, all implemented. This folder holds their combined **why** ([proposal.md](./proposal.md)),
**how and why not otherwise** ([design.md](./design.md)), **what shipped** ([tasks.md](./tasks.md)) and the
resulting **behavioural contract** ([specs/](./specs/)).

## The arc

The module started as a thin mirror of Keycloak with authorization read from JWT role claims. It ends with the
app as the access-control plane: roles live in the app database, the mirror is populated by the app, and the app
can create users in the identity provider itself.

```
JWT role claims are the truth          ADR-0009        the app is the truth
        │                                                      │
        ▼                                                      ▼
  RoleSyncJob mirrors realm roles              UserRole assignments in the app DB
  CurrentUserPermissions reads claims          CurrentUserPermissions reads UserRole
  Users table has no writer                    KeycloakUserSyncJob upserts every user
  no way to create a user                      POST /api/identity/users
```

The governing decisions live in three ADRs, which this folder does not restate:

| ADR | What it fixes |
|---|---|
| [0005](../adr/0005-local-uuid-canonical-identity.md) | The local UUID is the canonical user identity; the IdP subject is a boundary concern |
| [0008](../adr/0008-in-app-permission-based-authorization.md) | Permission-based authorization owned by the app, not module-role grants |
| [0009](../adr/0009-app-authoritative-user-role-assignment.md) | User→role assignment is app-authoritative, fail-closed |

## The changes, in dependency order

The letters C1–C3 are how the changes refer to each other; they are the ADR-0009 rollout steps, and the order
matters because C2 removes everyone's access unless C3 has already run.

| # | Change | What it did |
|---|---|---|
| C1 | `add-user-role-assignment` | `UserRole` aggregate, assign/revoke/list endpoints, in-app role creation |
| C3 | `seed-access-admin` | Startup task guaranteeing a configured admin holds the bootstrap role — the escape hatch from the chicken-and-egg C2 creates |
| C2 | `authz-from-db-user-roles` | The flip: permissions resolve from `UserRole`, not JWT claims. Keycloak role mirror retired |
| — | `honor-user-active-state` | Inactive user resolves to no permissions — shipped *before* the mirror could introduce inactive users |
| — | `mirror-keycloak-users` | The sync job upserts every Keycloak user into `Users` instead of only detecting missing rows |
| — | `add-identity-me` | `GET /api/identity/me` — identity plus effective permissions |
| — | `me-profile-from-token` | `/me` profile fields read from the token, mirror only for id and active state |
| — | `gate-user-endpoints-on-authz` | User-directory reads gated on `authz.read` |
| — | `complete-authz-catalog-crud` | Update/delete for roles and permissions, with the guards that prevent lock-out |
| — | `add-user-role-audit-log` | Append-only history of who granted or revoked what |
| — | `include-roles-in-user-list` | Role keys inline on user responses, batched — no N+1 |
| — | `add-user-list-filters` | Search, role filter and include-inactive on the user list |
| — | `add-manual-user-sync-trigger` | `POST /api/identity/users/sync` to run the mirror out of band |
| — | `add-create-user` | `POST /api/identity/users` creates in Keycloak and mirrors locally; flag-gated temporary-password variant |
| — | `validate-manager-user` | SRM's `managerUserId` must name an active user — the `IUserDirectory` cross-module seam |

`validate-manager-user` is an SRM change, included here because it introduces the seam other modules use to reach
Identity and because it is where the module's user references stopped being unchecked.

## Two recurring themes

**Fail-closed, everywhere.** An unmirrored subject, an inactive user, a user with no assignment — each resolves to
an empty permission set rather than an error or a default. `sadaqa_erp`'s baseline grant (`SelfService:Admin` for
every active user) was examined and deliberately not copied: it exists to satisfy a `CanAccess` gate sadaqa does not
have, and it would grant everyone a role for no reason.

**`sadaqa_erp` as reference, not as template.** Most of these changes name a sadaqa equivalent and then say where
they diverge. The pattern is copied where it solves the same problem (the sync job's upsert, the seed admin task,
the create-user contract) and refused where sadaqa's model differs (module-role grants, the baseline grant, the
`Result`-returning directory client). `design.md` records each of those calls.

## What is not here

Operational Keycloak setup — service-account roles, the client-vs-SPA distinction, the token-cache and
full-scope gotchas — lives in [`backend/keycloak/README.md`](../../keycloak/README.md), which is versioned and is
the right home for it.
