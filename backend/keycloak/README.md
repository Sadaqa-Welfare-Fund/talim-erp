# Keycloak realm import

`realm-import.json` is an **optional shortcut** for local setup — it creates the realm, an `Identity.Admin`
realm role, two public SPA portal clients (`erp-portal`, `talim.erp-public`), and a confidential
`identity-admin` service-account client used by the `KeycloakUserSyncJob`. It is a **starting point**: review
redirect URIs, secrets, and flows before any non-local use.

## Import it

In the Keycloak admin console (dev: <http://localhost:8080>, admin/admin): **Create realm → Resource file →**
select `keycloak/realm-import.json`. Or via the CLI:

```bash
# inside the running keycloak container
/opt/keycloak/bin/kc.sh import --file /path/to/realm-import.json
```

## After import — finish these manually

1. **Service-account roles for sync** — see [Service-account roles](#service-account-roles) below. Without
   them every Admin API call returns **403**.
2. **Rotate the secret:** replace `CHANGE_ME_dev_only` on `identity-admin` and set it as
   `Identity:Keycloak:ClientSecret` — see [Where the config lives](#where-the-config-lives). Never in source.
3. **Assign `Identity.Admin`** to whichever users should reach the Identity admin endpoints.

## Service-account roles

The `identity-admin` service account needs **client roles of the `realm-management` client** — not realm
roles. Console path:

```
Clients → identity-admin → Service account roles → Assign role
  → change the filter dropdown from "Filter by realm roles"
                              to   "Filter by clients"        ← easy to miss
  → search "realm-management"
```

Assign these three:

| Role | Grants |
|---|---|
| `view-users` | read and enumerate users — what the sync job needs |
| `manage-users` | create/update users, reset passwords, realm role-mappings |
| `view-realm` | read the realm role catalog |

Avoid `realm-admin`: it is the composite that grants everything.

### Which role each operation needs

`KeycloakDirectoryClient` / `KeycloakRoleClient` map to these Admin API calls. `GET users` (the sync job),
`POST users` (admin-driven user creation) and the member-lifecycle calls (deactivate / reactivate / delete from Team
Management) run today; the rest are implemented and require their role once the corresponding flow is wired.

| Client method | Admin API call | Role |
|---|---|---|
| `GetUsersPagedAsync` (sync job) | `GET users` | `view-users` |
| `UserExistsAsync`, `GetUserDisplayNameAsync` | `GET users/{id}` | `view-users` |
| `CreateUserAsync`, `CreateUserWithTempPasswordAsync` | `POST users` | `manage-users` |
| `UpdateUserNameAsync` | `PUT users/{id}` | `manage-users` |
| `ResetTemporaryPasswordAsync` | `PUT users/{id}/reset-password` | `manage-users` |
| `GetUserRealmRolesAsync` | `GET users/{id}/role-mappings/realm` | `view-users` |
| `AssignRealmRoleAsync`, `RevokeRealmRoleAsync` | `POST`/`DELETE users/{id}/role-mappings/realm` | `manage-users` + `view-realm` |
| `GetAllRealmRolesAsync` | `GET roles` | `view-realm` |
| `SetUserEnabledAsync` (deactivate / reactivate member) | `PUT users/{id}` (`{"enabled": …}`) | `manage-users` |
| `LogoutUserAsync` (deactivate member) | `POST users/{id}/logout` | `manage-users` |
| `DeleteUserAsync` (delete member) | `DELETE users/{id}` | `manage-users` |

`AssignRealmRoleAsync` creates the realm role when it does not exist yet (`POST roles`), which additionally
requires **`manage-realm`**. Grant it only if the app is expected to create realm roles on the fly;
pre-creating the roles in the console keeps the service account at the lower privilege.

### Full scope allowed

**Clients → identity-admin → Client scopes → Setup → Full scope allowed.** When this is **Off**, assigned
service-account roles are stripped from the issued token — the console shows them assigned and the API still
returns 403. Either leave it On, or add `realm-management` explicitly to the client's scope.

## Where the config lives

Under Aspire, `AppHost` injects `Identity__Keycloak__*` as environment variables into the gateway, and those
**override** `Talim.Erp.ApiGateway/appsettings.json`. Editing the gateway's file has no effect while running
under the AppHost. Set the values on the AppHost instead (it has a `UserSecretsId`):

```bash
cd backend
dotnet user-secrets --project Talim.Erp.AppHost set "Identity:Keycloak:ClientId" "identity-admin"
dotnet user-secrets --project Talim.Erp.AppHost set "Identity:Keycloak:ClientSecret" "<secret>"
```

`AppHost.cs` falls back to the ERP portal's client id when `Identity:Keycloak:ClientId` is unset — which
silently points the sync job at the public SPA client. Always set it explicitly.

## Troubleshooting

**The token is cached.** `KeycloakTokenProvider` is a singleton and reuses the access token until ~30s before
expiry (Keycloak's default lifespan is 5 minutes). After changing roles, scopes, or the secret, **restart the
AppHost** — otherwise you keep hitting the old token and see a stale failure for several minutes.

Decode the service-account token to see what it actually carries:

```bash
TOKEN=$(curl -s -X POST "$KC_BASE/realms/$REALM/protocol/openid-connect/token" \
  -d grant_type=client_credentials -d client_id=identity-admin -d client_secret="$SECRET" \
  | python3 -c 'import sys,json; print(json.load(sys.stdin)["access_token"])')

echo "$TOKEN" | cut -d. -f2 | base64 -d 2>/dev/null | python3 -m json.tool | grep -A6 resource_access
```

`resource_access` holding only `account` means no admin role reached the token.

| Symptom | Meaning | Fix |
|---|---|---|
| `401` on `POST /token`, `unauthorized_client` | client is public, or service accounts are disabled | make the client confidential with *Service accounts roles* on |
| `401` on `POST /token`, `invalid_client` | wrong or rotated secret, or client in another realm | re-copy the secret from the Credentials tab |
| `401` on an Admin API call | no/invalid bearer — e.g. `ClientId`/`ClientSecret` unset, so the empty `ApiToken` was sent | set both via user-secrets, restart |
| `403` on an Admin API call | token is valid, service account lacks the role | assign the role above, check *Full scope allowed*, restart |
| Deactivate / Reactivate / Delete member answers `502` "The identity provider refused the change…" | Keycloak answered `403`: the `identity-admin` service account lacks `manage-users` (or *Full scope allowed* is Off) | assign `manage-users`, check *Full scope allowed*, restart |
| `403` returning HTML instead of JSON | a proxy in front of Keycloak is blocking `/admin/*` | check the reverse proxy, not Keycloak |

See [`GETTING_STARTED.md`](../GETTING_STARTED.md) for the full walkthrough and the manual alternative.
