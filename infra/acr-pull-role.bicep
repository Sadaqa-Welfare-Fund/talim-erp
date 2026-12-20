// AcrPull for the Talim managed identity on Sadaqa's shared container registry
// (acrqllh6xdiuwqkq, rg-sadaqa-erp-prod). This is the single deliberate
// cross-resource-group -- and cross-product -- reference: Talim reuses the
// registry to avoid a second Basic registry's cost and management. Sadaqa
// images live in their own repositories (talim-apigateway, talim-frontend).
//
// Deploy against rg-sadaqa-erp-prod:
//   az deployment group create -g rg-sadaqa-erp-prod \
//     --template-file infra/acr-pull-role.bicep \
//     --parameters acrName=acrqllh6xdiuwqkq principalId=<mi principal id>

@description('Name of the shared container registry.')
param acrName string

@description('Principal id (object id) of the Talim user-assigned managed identity.')
param principalId string

var acrPullRoleDefinitionId = '7f951dda-4ed3-4680-a7ca-43fe172d538d'

resource acr 'Microsoft.ContainerRegistry/registries@2024-11-01-preview' existing = {
  name: acrName
}

resource acrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(acr.id, principalId, acrPullRoleDefinitionId)
  scope: acr
  properties: {
    principalId: principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPullRoleDefinitionId)
  }
}
