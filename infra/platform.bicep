// Every Talim ERP platform resource, in rg-talim-erp. Adapted from
// sadaqa_erp/infra/staging/platform.bicep,
// which was designed for exactly this cost profile: a low-traffic app on the
// cheapest SKUs that still exercise the real services.
//
// SKUs: Postgres B1ms Burstable, Redis Basic C0 (no SLA -- serves the
// gateway output cache AND the Nuxt OIDC session store, so sessions survive
// deploys), storage LRS, Log Analytics capped at 1 GB/day, consumption-only
// Container Apps environment (no base cost).
//
// The container registry is deliberately NOT here: Talim shares Sadaqa's
// acrqllh6xdiuwqkq (rg-sadaqa-erp-prod). infra/acr-pull-role.bicep grants
// this group's managed identity AcrPull there, deployed separately against
// that resource group.

@description('Deployment region. australiaeast, co-located with the shared registry.')
param location string = resourceGroup().location

@description('Tags applied to every resource.')
param tags object = {
  Application: 'Talim-ERP'
  Environment: 'Production'
  ManagedBy: 'bicep'
  CostCenter: 'Talim-ERP'
}

param managedIdentityName string = 'mi-talim-erp'
param logAnalyticsName string = 'law-talim-erp'
param containerAppsEnvironmentName string = 'cae-talim-erp'
param keyVaultName string = 'kv-talim-erp'
param storageAccountName string = 'sttalimerp'
param postgresServerName string = 'psql-talim-erp'
param redisName string = 'redis-talim-erp'

@description('Postgres administrator login.')
param postgresAdminUsername string = 'postgres'

@secure()
@description('Postgres administrator password. Generate with `openssl rand -base64 32`, pass inline at deploy time, never commit. Azure rejects passwords containing the account name.')
param postgresAdminPassword string

@description('Create the Key Vault Secrets User assignment for the managed identity. Needs User Access Administrator on the vault.')
param grantKeyVaultSecretsUser bool = false

@description('Daily Log Analytics ingestion cap in GB -- the only unbounded cost in the group. NOTE: when the cap is hit, ingestion STOPS silently until the next day.')
param logAnalyticsDailyQuotaGb int = 1

@description('Log Analytics retention in days.')
param logAnalyticsRetentionDays int = 30

// The per-module databases the gateway migrates at startup -- from
// backend/deploy/README.md and the module registrations. A database that
// exists in configuration but not on the server crash-loops the new revision
// while the old one keeps serving; add new modules HERE first.
var databaseNames = [
  'identitydb'
  'notificationsdb'
  'messagingdb'
  'srmdb'
]

var keyVaultSecretsUserRoleDefinitionId = '4633458b-17de-408a-b874-0445c86b69e6'

resource managedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: managedIdentityName
  location: location
  tags: tags
}

resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2022-10-01' = {
  name: logAnalyticsName
  location: location
  tags: tags
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: logAnalyticsRetentionDays
    workspaceCapping: {
      dailyQuotaGb: logAnalyticsDailyQuotaGb
    }
  }
}

resource containerAppsEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: containerAppsEnvironmentName
  location: location
  tags: tags
  properties: {
    // Consumption only: no base cost while idle, which is the whole point
    // for a not-busy application.
    workloadProfiles: [
      {
        name: 'Consumption'
        workloadProfileType: 'Consumption'
      }
    ]
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logAnalytics.properties.customerId
        sharedKey: logAnalytics.listKeys().primarySharedKey
      }
    }
  }
}

resource keyVault 'Microsoft.KeyVault/vaults@2024-11-01' = {
  name: keyVaultName
  location: location
  tags: tags
  properties: {
    tenantId: subscription().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    // RBAC. Owner on the subscription does NOT grant secret access under
    // RBAC -- a human seeding secrets needs Key Vault Secrets Officer
    // explicitly.
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 7
    // enablePurgeProtection deliberately OMITTED (not false): once on it can
    // never be turned off, and an unpurgeable soft-deleted vault would block
    // redeploying under the same name.
    publicNetworkAccess: 'Enabled'
  }
}

resource storageAccount 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: storageAccountName
  location: location
  tags: tags
  sku: {
    name: 'Standard_LRS'
  }
  kind: 'StorageV2'
  properties: {
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
    allowBlobPublicAccess: false
    // Shared key ON, unlike Sadaqa: Sadaqa's FileStorageServiceExtensions
    // constructs BlobServiceClient from a CONNECTION STRING (key-based), not
    // a URI + DefaultAzureCredential. Flip this off if/when the code moves
    // to identity-based access. No module calls CreateFileStorageService
    // yet, so no containers are pre-created -- the service creates its own.
    allowSharedKeyAccess: true
  }
}

resource postgres 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
  name: postgresServerName
  location: location
  tags: tags
  sku: {
    name: 'Standard_B1ms'
    tier: 'Burstable'
  }
  properties: {
    version: '16'
    administratorLogin: postgresAdminUsername
    administratorLoginPassword: postgresAdminPassword
    storage: {
      storageSizeGB: 32
      autoGrow: 'Disabled'
    }
    backup: {
      backupRetentionDays: 7
      geoRedundantBackup: 'Disabled'
    }
    highAvailability: {
      mode: 'Disabled'
    }
    network: {
      publicNetworkAccess: 'Enabled'
    }
    authConfig: {
      passwordAuth: 'Enabled'
      activeDirectoryAuth: 'Disabled'
    }
  }
}

// Allow traffic from Azure services (the Container App has no stable
// outbound IP). 0.0.0.0-0.0.0.0 is Azure's sentinel for "any Azure
// service", not "any IP".
resource postgresFirewall 'Microsoft.DBforPostgreSQL/flexibleServers/firewallRules@2024-08-01' = {
  parent: postgres
  name: 'AllowAllAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

// @batchSize(1) serialises database creation: a flexible server rejects
// concurrent child writes while Updating, and parallel creation is the most
// common way this template fails intermittently.
@batchSize(1)
resource databases 'Microsoft.DBforPostgreSQL/flexibleServers/databases@2024-08-01' = [for name in databaseNames: {
  parent: postgres
  name: name
  properties: {
    charset: 'UTF8'
    collation: 'en_US.utf8'
  }
  dependsOn: [
    postgresFirewall
  ]
}]

// Azure only lets CREATE EXTENSION run for names in this allowlist, and the value REPLACES the whole list
// (nothing else is allowlisted today). The SRM search migration needs both. It must be deployed BEFORE the
// release that carries that migration, or the gateway's startup migration fails. Serialised after the databases
// for the same reason as above: the server rejects concurrent child writes while Updating.
resource postgresExtensions 'Microsoft.DBforPostgreSQL/flexibleServers/configurations@2024-08-01' = {
  parent: postgres
  name: 'azure.extensions'
  properties: {
    value: 'PG_TRGM,UNACCENT'
    source: 'user-override'
  }
  dependsOn: [
    databases
  ]
}

resource redis 'Microsoft.Cache/redis@2024-03-01' = {
  name: redisName
  location: location
  tags: tags
  properties: {
    sku: {
      name: 'Basic'
      family: 'C'
      capacity: 0
    }
    enableNonSslPort: false
    minimumTlsVersion: '1.2'
    redisVersion: '6'
  }
}

// Granting KV roles needs User Access Administrator on the vault. Thein grants
// Key Vault Secrets User to the managed identity manually, so this stays off
// unless the deployer holds that permission.
resource keyVaultSecretsUser 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (grantKeyVaultSecretsUser) {
  name: guid(keyVault.id, managedIdentity.id, keyVaultSecretsUserRoleDefinitionId)
  scope: keyVault
  properties: {
    principalId: managedIdentity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUserRoleDefinitionId)
  }
}

output managedIdentityName string = managedIdentity.name
output managedIdentityPrincipalId string = managedIdentity.properties.principalId
output managedIdentityClientId string = managedIdentity.properties.clientId
output containerAppsEnvironmentName string = containerAppsEnvironment.name
output containerAppsEnvironmentDefaultDomain string = containerAppsEnvironment.properties.defaultDomain
output keyVaultName string = keyVault.name
output keyVaultUri string = keyVault.properties.vaultUri
output storageAccountName string = storageAccount.name
output postgresServerName string = postgres.name
output postgresFqdn string = postgres.properties.fullyQualifiedDomainName
output redisName string = redis.name
output redisHostName string = redis.properties.hostName
