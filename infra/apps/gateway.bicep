// Talim.Erp.ApiGateway Container App -- the single backend container (all
// modules register into it). Adapted from sadaqa_erp/infra/apps/api-gateway.bicep
// minus the multi-environment prefix machinery: one environment, one vault,
// unprefixed secret names.
//
// Deploy:
//   az deployment group create -g rg-talim-erp \
//     --template-file infra/apps/gateway.bicep \
//     --parameters image=acrqllh6xdiuwqkq.azurecr.io/talim-apigateway:<sha>
//
// Secrets are Key Vault references (kv-talim-erp) resolved by the managed
// identity: connection strings, redis, blob, and the Keycloak client secret.
// Seed them out-of-band before the first deploy; a missing secret does not
// fail the template -- the revision crash-loops while the old one serves.

@description('Deployment region (must match the ACA environment).')
param location string = resourceGroup().location

param tags object = {
  Application: 'Talim-ERP'
  Environment: 'Production'
  ManagedBy: 'bicep'
  CostCenter: 'Talim-ERP'
}

param containerAppsEnvironmentName string = 'cae-talim-erp'
param managedIdentityName string = 'mi-talim-erp'
param keyVaultName string = 'kv-talim-erp'
param containerAppName string = 'talim-apigateway'

@description('Gateway image (full ref incl. tag), e.g. acrqllh6xdiuwqkq.azurecr.io/talim-apigateway:<sha>.')
param image string

@description('Allowed browser origin for the web frontend (Cors__WebOrigin).')
param corsWebOrigin string = 'https://erp.talim.org.au'

@description('Keycloak base URL -- the hosted instance shared with SADAQA.')
param keycloakBaseUrl string = 'https://auth.sadaqa.org.au'

@description('Keycloak realm.')
param keycloakRealm string = 'talim.erp'

@description('Keycloak client id for the backend. Pairs with keycloak-client-secret for the CLIENT-CREDENTIALS flow the KeycloakUserSyncJob uses. Deliberately ONE combined client (erp-portal: standard flow for browser login AND service-account with realm-management view-users/query-users for the sync) -- decided 2026-08-10 for a 4-user app; split into a separate service-account client if the admin-capable secret ever needs to stop living in the web tier.')
param keycloakClientId string = 'erp-portal'

@description('Optional build sha surfaced in logs/version endpoints. Blank is fine.')
param buildSha string = ''

@description('Email of the user SeedAccessAdminTask grants the bootstrap admin role (platform-admin) at startup. The user must already be synced from Keycloak. Empty seeds nobody.')
param seedAdminEmail string = ''

@description('Keycloak subject (sub) SeedAccessAdminTask grants the bootstrap admin role. Unlike the email path this provisions a minimal User row when the subject has not been synced yet, so it works on a fresh deployment. Empty seeds nobody by subject.')
param seedAdminSubject string = ''

resource env 'Microsoft.App/managedEnvironments@2024-03-01' existing = {
  name: containerAppsEnvironmentName
}

resource mi 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = {
  name: managedIdentityName
}

resource kv 'Microsoft.KeyVault/vaults@2024-11-01' existing = {
  name: keyVaultName
}

resource gateway 'Microsoft.App/containerApps@2024-03-01' = {
  name: containerAppName
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${mi.id}': {}
    }
  }
  properties: {
    environmentId: env.id
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        transport: 'auto'
        allowInsecure: false
      }
      registries: [
        {
          server: 'acrqllh6xdiuwqkq.azurecr.io'
          identity: mi.id
        }
      ]
      secrets: [
        { name: 'connectionstrings--identitydb', keyVaultUrl: '${kv.properties.vaultUri}secrets/connectionstrings--identitydb', identity: mi.id }
        { name: 'connectionstrings--notificationsdb', keyVaultUrl: '${kv.properties.vaultUri}secrets/connectionstrings--notificationsdb', identity: mi.id }
        { name: 'connectionstrings--messagingdb', keyVaultUrl: '${kv.properties.vaultUri}secrets/connectionstrings--messagingdb', identity: mi.id }
        { name: 'connectionstrings--srmdb', keyVaultUrl: '${kv.properties.vaultUri}secrets/connectionstrings--srmdb', identity: mi.id }
        { name: 'connectionstrings--redis', keyVaultUrl: '${kv.properties.vaultUri}secrets/connectionstrings--redis', identity: mi.id }
        { name: 'connectionstrings--blobconnection', keyVaultUrl: '${kv.properties.vaultUri}secrets/connectionstrings--blobconnection', identity: mi.id }
        { name: 'keycloak-client-secret', keyVaultUrl: '${kv.properties.vaultUri}secrets/keycloak-client-secret', identity: mi.id }
      ]
    }
    template: {
      containers: [
        {
          name: containerAppName
          image: image
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'ConnectionStrings__identitydb', secretRef: 'connectionstrings--identitydb' }
            { name: 'ConnectionStrings__notificationsdb', secretRef: 'connectionstrings--notificationsdb' }
            { name: 'ConnectionStrings__messagingdb', secretRef: 'connectionstrings--messagingdb' }
            { name: 'ConnectionStrings__srmdb', secretRef: 'connectionstrings--srmdb' }
            { name: 'ConnectionStrings__redis', secretRef: 'connectionstrings--redis' }
            { name: 'ConnectionStrings__BlobConnection', secretRef: 'connectionstrings--blobconnection' }
            { name: 'Identity__Keycloak__BaseUrl', value: keycloakBaseUrl }
            { name: 'Identity__Keycloak__Realm', value: keycloakRealm }
            { name: 'Identity__Keycloak__ClientId', value: keycloakClientId }
            { name: 'Identity__Keycloak__ClientSecret', secretRef: 'keycloak-client-secret' }
            // Root Keycloak__* section: a DIFFERENT consumer from Identity__Keycloak__*.
            // GatewayServiceCollectionExtensions.ConfigureAuthentication reads these to
            // register JWT bearer auth, and silently SKIPS registration when they are
            // absent -- every authenticated endpoint then 500s with "Unable to find the
            // required 'IAuthenticationService'" (hit in prod 2026-08-11).
            { name: 'KEYCLOAK__BASEURL', value: keycloakBaseUrl }
            { name: 'KEYCLOAK__REALM', value: keycloakRealm }
            { name: 'KEYCLOAK__PORTALS__ERP__CLIENTID', value: keycloakClientId }
            // MUST be set explicitly: appsettings.json ships Authority as ""
            // (empty string, not null), which survives the code's ??-only
            // fallback chain, fails IsNullOrWhiteSpace, and silently disables
            // authentication even with BaseUrl/Realm/ClientId all present.
            { name: 'KEYCLOAK__PORTALS__ERP__AUTHORITY', value: '${keycloakBaseUrl}/realms/${keycloakRealm}' }
            { name: 'Cors__WebOrigin', value: corsWebOrigin }
            // Email CTAs (notifications) link back to the portal. Without this they point at localhost:3000.
            { name: 'Notifications__Portal__BaseUrl', value: corsWebOrigin }
            // Without this the bootstrapper and SeedAccessAdminTask are no-ops (option defaults to null;
            // only the AppHost sets it locally) and the seed admin boots with zero permissions.
            { name: 'Authorization__BootstrapAdminRole', value: 'platform-admin' }
            { name: 'Access__SeedAdminEmails__0', value: seedAdminEmail }
            { name: 'Access__SeedAdminSubject', value: seedAdminSubject }
            { name: 'BUILD_SHA', value: buildSha }
          ]
          probes: [
            {
              type: 'Startup'
              httpGet: {
                path: '/alive'
                port: 8080
              }
              initialDelaySeconds: 5
              periodSeconds: 5
              // EF migrations run at startup on a B1ms Postgres; 60 * 5s
              // gives them five minutes before the revision is declared dead.
              failureThreshold: 60
            }
            {
              type: 'Liveness'
              httpGet: {
                path: '/alive'
                port: 8080
              }
              periodSeconds: 30
              failureThreshold: 3
            }
            {
              type: 'Readiness'
              httpGet: {
                path: '/health'
                port: 8080
              }
              periodSeconds: 10
              failureThreshold: 3
            }
          ]
        }
      ]
      scale: {
        // min 1: cold-starting the gateway replays migrations + health gates
        // and takes minutes -- not worth the pennies saved for the backend.
        minReplicas: 1
        maxReplicas: 2
      }
    }
  }
}

output fqdn string = gateway.properties.configuration.ingress.fqdn
