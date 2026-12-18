// Talim ERP Nuxt SSR frontend Container App. Adapted from
// sadaqa_erp/infra/apps/erp-web.bicep, one environment, unprefixed secrets.
//
// Deploy:
//   az deployment group create -g rg-talim-erp \
//     --template-file infra/apps/frontend.bicep \
//     --parameters image=acrqllh6xdiuwqkq.azurecr.io/talim-frontend:<sha> \
//     --parameters apiGatewayUrl=https://<gateway fqdn> \
//     --parameters frontendOrigin=https://<frontend fqdn or erp.talim.org.au>
//
// OIDC session secrets live in kv-talim-erp: nuxt-oidc-token-key (AES, 44
// base64 chars = 32 bytes -- NOT 48), nuxt-oidc-session-secret and
// nuxt-oidc-auth-session-secret (>=48 chars each; shorter = login loop),
// keycloak-frontend-client-secret, redis-host and redis-password.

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
param containerAppName string = 'talim-frontend'

@description('Frontend image (full ref incl. tag).')
param image string

@description('Backend gateway base URL (server-only; Nitro proxies to it).')
param apiGatewayUrl string

@description('Public origin this app serves on, e.g. https://erp.talim.org.au. Builds the OIDC redirect URI and the proxy CSRF origin check.')
param frontendOrigin string

@description('Keycloak realm base URL for nuxt-oidc.')
param keycloakRealmUrl string = 'https://auth.sadaqa.org.au/realms/talim.erp'

@description('Keycloak client id the frontend logs in with.')
param keycloakClientId string = 'erp-portal'

@description('Optional custom domain (e.g. erp.talim.org.au). Leave blank to serve on the default *.azurecontainerapps.io FQDN.')
param customDomainName string = ''

@description('Managed certificate resource ID for customDomainName. Required only when customDomainName is set.')
param customDomainCertificateId string = ''

resource env 'Microsoft.App/managedEnvironments@2024-03-01' existing = {
  name: containerAppsEnvironmentName
}

resource mi 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = {
  name: managedIdentityName
}

resource kv 'Microsoft.KeyVault/vaults@2024-11-01' existing = {
  name: keyVaultName
}

var hasCustomDomain = !empty(customDomainName)

resource frontend 'Microsoft.App/containerApps@2024-03-01' = {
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
        targetPort: 3000
        transport: 'auto'
        allowInsecure: false
        customDomains: hasCustomDomain ? [
          {
            name: customDomainName
            bindingType: 'SniEnabled'
            certificateId: customDomainCertificateId
          }
        ] : null
      }
      registries: [
        {
          server: 'acrqllh6xdiuwqkq.azurecr.io'
          identity: mi.id
        }
      ]
      secrets: [
        { name: 'nuxt-oidc-token-key', keyVaultUrl: '${kv.properties.vaultUri}secrets/nuxt-oidc-token-key', identity: mi.id }
        { name: 'nuxt-oidc-session-secret', keyVaultUrl: '${kv.properties.vaultUri}secrets/nuxt-oidc-session-secret', identity: mi.id }
        { name: 'nuxt-oidc-auth-session-secret', keyVaultUrl: '${kv.properties.vaultUri}secrets/nuxt-oidc-auth-session-secret', identity: mi.id }
        { name: 'keycloak-frontend-client-secret', keyVaultUrl: '${kv.properties.vaultUri}secrets/keycloak-frontend-client-secret', identity: mi.id }
        { name: 'redis-host', keyVaultUrl: '${kv.properties.vaultUri}secrets/redis-host', identity: mi.id }
        { name: 'redis-password', keyVaultUrl: '${kv.properties.vaultUri}secrets/redis-password', identity: mi.id }
      ]
    }
    template: {
      containers: [
        {
          name: containerAppName
          image: image
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            { name: 'NODE_ENV', value: 'production' }
            { name: 'NUXT_API_GATEWAY_URL', value: apiGatewayUrl }
            { name: 'NUXT_APP_ORIGIN', value: frontendOrigin }
            { name: 'NUXT_OIDC_PROVIDERS_KEYCLOAK_BASE_URL', value: keycloakRealmUrl }
            { name: 'NUXT_OIDC_PROVIDERS_KEYCLOAK_CLIENT_ID', value: keycloakClientId }
            { name: 'NUXT_OIDC_PROVIDERS_KEYCLOAK_CLIENT_SECRET', secretRef: 'keycloak-frontend-client-secret' }
            { name: 'NUXT_OIDC_PROVIDERS_KEYCLOAK_REDIRECT_URI', value: '${frontendOrigin}/auth/keycloak/callback' }
            { name: 'NUXT_OIDC_PROVIDERS_KEYCLOAK_LOGOUT_REDIRECT_URI', value: '${frontendOrigin}/' }
            { name: 'NUXT_OIDC_TOKEN_KEY', secretRef: 'nuxt-oidc-token-key' }
            { name: 'NUXT_OIDC_SESSION_SECRET', secretRef: 'nuxt-oidc-session-secret' }
            { name: 'NUXT_OIDC_AUTH_SESSION_SECRET', secretRef: 'nuxt-oidc-auth-session-secret' }
            { name: 'NUXT_REDIS_HOST', secretRef: 'redis-host' }
            { name: 'NUXT_REDIS_PASSWORD', secretRef: 'redis-password' }
          ]
          probes: [
            {
              type: 'Liveness'
              httpGet: {
                path: '/'
                port: 3000
              }
              initialDelaySeconds: 10
              periodSeconds: 30
              failureThreshold: 3
            }
          ]
        }
      ]
      scale: {
        // min 1 (~AU$12-15/mo): scale-to-zero meant every visit after an idle
        // spell waited out a full container cold start -- "the site keeps
        // loading" -- which a daily-use tool hits every single morning.
        minReplicas: 1
        maxReplicas: 2
      }
    }
  }
}

output fqdn string = frontend.properties.configuration.ingress.fqdn
