// Underwriting Team in a Day — Caldova Life (fictional life insurer).
// Deploys the Microsoft Foundry account, project and model deployment that host
// the underwriting agents, the Azure AI Search service for the uw_knowledge
// index, monitoring and tracing, storage, Key Vault, and the backend Web App
// (Blazor workbench + agent APIs + the MCP server the agents call back into).

@description('Base resource name abbreviation for Caldova Life underwriting')
param baseName string = 'caldovauw'

@description('Azure region for Foundry, monitoring, storage and Key Vault')
param location string = 'eastus2'

@description('Azure region for the App Service plan and web app (can differ from location when regional App Service quota is exhausted)')
param appServiceLocation string = location

@description('Azure region for Azure AI Search')
param searchLocation string = location

@description('Model deployment name (and model) the agents use')
param modelName string = 'gpt-5.5'

@description('Model version')
param modelVersion string = '2026-04-24'

@description('Model deployment SKU')
param modelSkuName string = 'DataZoneStandard'

@description('Model capacity (thousands of tokens a minute)')
param modelCapacity int = 600

@description('Principal object IDs (users or groups) to grant access to the deployed resources')
param principals array = []

var commonTags = {
  workload: 'caldova-underwriting'
  demo: 'underwriting-team-in-a-day'
}

var foundryName = 'aif-${baseName}'
var aiSearchName = toLower('search-${baseName}')
var logAnalyticsName = 'log-${baseName}'
var appInsightsName = 'appi-${baseName}'
var storageAccountName = toLower('st${baseName}')
var keyVaultName = 'kv-${baseName}'
var appServicePlanName = 'asp-${baseName}'
var backendAppName = 'app-${baseName}-backend'
var searchIndexName = 'uw_knowledge'

// ---------------------------------------------------------------------------
// Monitoring (Log Analytics + Application Insights)
// ---------------------------------------------------------------------------
module monitoring 'monitoring.bicep' = {
  name: 'monitoringDeployment'
  params: {
    logAnalyticsName: logAnalyticsName
    appInsightsName: appInsightsName
    location: location
    tags: commonTags
  }
}

// ---------------------------------------------------------------------------
// Storage Account and Key Vault
// ---------------------------------------------------------------------------
module storage 'storage.bicep' = {
  name: 'storageDeployment'
  params: {
    name: storageAccountName
    location: location
    tags: commonTags
  }
}

module keyVault 'keyvault.bicep' = {
  name: 'keyVaultDeployment'
  params: {
    name: keyVaultName
    location: location
    tags: commonTags
  }
}

// ---------------------------------------------------------------------------
// Azure AI Search (uw_knowledge index)
// ---------------------------------------------------------------------------
module aiSearch 'aisearch.bicep' = {
  name: 'aiSearchDeployment'
  params: {
    name: aiSearchName
    location: searchLocation
    tags: commonTags
  }
}

// ---------------------------------------------------------------------------
// Microsoft Foundry (account + project + model deployment + connections)
// ---------------------------------------------------------------------------
module foundry 'foundry.bicep' = {
  name: 'foundryDeployment'
  params: {
    name: foundryName
    location: location
    tags: commonTags
    aiSearchEndpoint: aiSearch.outputs.endpoint
    aiSearchResourceId: aiSearch.outputs.id
    appInsightsName: monitoring.outputs.appInsightsName
    modelName: modelName
    modelVersion: modelVersion
    modelSkuName: modelSkuName
    modelCapacity: modelCapacity
  }
}

// ---------------------------------------------------------------------------
// App Service plan + backend Web App
// ---------------------------------------------------------------------------
module appService 'appservice.bicep' = {
  name: 'appServiceDeployment'
  params: {
    appServicePlanName: appServicePlanName
    backendAppName: backendAppName
    location: appServiceLocation
    tags: commonTags
    appInsightsConnectionString: monitoring.outputs.appInsightsConnectionString
    appInsightsInstrumentationKey: monitoring.outputs.appInsightsInstrumentationKey
    projectEndpoint: foundry.outputs.projectEndpoint
    modelDeploymentName: foundry.outputs.deploymentName
    searchConnectionId: foundry.outputs.aiSearchProjectConnectionId
    searchIndexName: searchIndexName
  }
}

resource foundryAccount 'Microsoft.CognitiveServices/accounts@2025-10-01-preview' existing = {
  name: foundryName
  dependsOn: [foundry]
}

var cognitiveServicesOpenAIUserRoleId = '5e0bd9bd-7b93-4f28-af87-19fc36ad61bd'
var azureAIUserRoleId = '53ca6127-db72-4b80-b1b0-d745d6d5456d'
var azureAIDeveloperRoleId = '64702f94-c441-49e6-a78b-ef80e0188fee'

resource principalOpenAIUserRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for principal in principals: {
  name: guid(foundryAccount.id, principal.id, cognitiveServicesOpenAIUserRoleId)
  scope: foundryAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', cognitiveServicesOpenAIUserRoleId)
    principalId: principal.id
    principalType: principal.principalType
  }
}]

resource principalAIUserRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for principal in principals: {
  name: guid(foundryAccount.id, principal.id, azureAIUserRoleId)
  scope: foundryAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', azureAIUserRoleId)
    principalId: principal.id
    principalType: principal.principalType
  }
}]

resource principalAIDeveloperRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for principal in principals: {
  name: guid(foundryAccount.id, principal.id, azureAIDeveloperRoleId)
  scope: foundryAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', azureAIDeveloperRoleId)
    principalId: principal.id
    principalType: principal.principalType
  }
}]

// ---------------------------------------------------------------------------
// Backend Web App managed identity → Foundry roles. The backend publishes the
// agent versions (CreateAgentVersion) and runs them through the Responses API.
// ---------------------------------------------------------------------------
resource backendOpenAIUserRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(foundryAccount.id, backendAppName, cognitiveServicesOpenAIUserRoleId)
  scope: foundryAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', cognitiveServicesOpenAIUserRoleId)
    principalId: appService.outputs.backendPrincipalId
    principalType: 'ServicePrincipal'
  }
}

resource backendAIUserRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(foundryAccount.id, backendAppName, azureAIUserRoleId)
  scope: foundryAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', azureAIUserRoleId)
    principalId: appService.outputs.backendPrincipalId
    principalType: 'ServicePrincipal'
  }
}

resource backendAIDeveloperRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(foundryAccount.id, backendAppName, azureAIDeveloperRoleId)
  scope: foundryAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', azureAIDeveloperRoleId)
    principalId: appService.outputs.backendPrincipalId
    principalType: 'ServicePrincipal'
  }
}

// ---------------------------------------------------------------------------
// Azure AI Search access
//   Foundry account & project identities → Search Index Data Reader + Search
//     Service Contributor (the AzureAISearchTool queries uw_knowledge with the
//     Foundry-side managed identity)
//   Backend Web App → Search Index Data Contributor
//   User principals → Search Index Data Contributor + Search Service
//     Contributor (ai-search/setup-index.ps1 creates the index and uploads)
// ---------------------------------------------------------------------------
var searchIndexDataReaderRoleId = '1407120a-92aa-4202-b7e9-c0e197c71c8f'
var searchIndexDataContributorRoleId = '8ebe5a00-799e-43f5-93ac-243d3dce84a7'
var searchServiceContributorRoleId = '7ca78c08-252a-4471-8644-bb5ff32d4ba0'

resource searchResource 'Microsoft.Search/searchServices@2024-06-01-preview' existing = {
  name: aiSearchName
  dependsOn: [aiSearch]
}

resource foundrySearchIndexDataReader 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(searchResource.id, foundryName, searchIndexDataReaderRoleId)
  scope: searchResource
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', searchIndexDataReaderRoleId)
    principalId: foundry.outputs.principalId
    principalType: 'ServicePrincipal'
  }
}

resource foundrySearchServiceContributor 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(searchResource.id, foundryName, searchServiceContributorRoleId)
  scope: searchResource
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', searchServiceContributorRoleId)
    principalId: foundry.outputs.principalId
    principalType: 'ServicePrincipal'
  }
}

resource foundryProjectSearchIndexDataReader 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(searchResource.id, '${foundryName}-project', searchIndexDataReaderRoleId)
  scope: searchResource
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', searchIndexDataReaderRoleId)
    principalId: foundry.outputs.projectPrincipalId
    principalType: 'ServicePrincipal'
  }
}

resource foundryProjectSearchServiceContributor 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(searchResource.id, '${foundryName}-project', searchServiceContributorRoleId)
  scope: searchResource
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', searchServiceContributorRoleId)
    principalId: foundry.outputs.projectPrincipalId
    principalType: 'ServicePrincipal'
  }
}

resource backendSearchIndexDataContributor 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(searchResource.id, backendAppName, searchIndexDataContributorRoleId)
  scope: searchResource
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', searchIndexDataContributorRoleId)
    principalId: appService.outputs.backendPrincipalId
    principalType: 'ServicePrincipal'
  }
}

resource principalSearchIndexDataContributor 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for principal in principals: {
  name: guid(searchResource.id, principal.id, searchIndexDataContributorRoleId)
  scope: searchResource
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', searchIndexDataContributorRoleId)
    principalId: principal.id
    principalType: principal.principalType
  }
}]

resource principalSearchServiceContributor 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for principal in principals: {
  name: guid(searchResource.id, principal.id, searchServiceContributorRoleId)
  scope: searchResource
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', searchServiceContributorRoleId)
    principalId: principal.id
    principalType: principal.principalType
  }
}]

// ---------------------------------------------------------------------------
// Outputs
// ---------------------------------------------------------------------------
output foundryAccountName string = foundry.outputs.accountName
output foundryAccountEndpoint string = foundry.outputs.accountEndpoint
output projectName string = foundry.outputs.projectName
output projectEndpoint string = foundry.outputs.projectEndpoint
output modelDeploymentName string = foundry.outputs.deploymentName

output appServicePlanName string = appService.outputs.appServicePlanName
output backendAppName string = appService.outputs.backendAppName
output backendAppHostName string = appService.outputs.backendAppHostName
output backendAppUrl string = appService.outputs.backendAppUrl

output storageAccountName string = storage.outputs.storageAccountName
output keyVaultName string = keyVault.outputs.keyVaultName
output appInsightsName string = monitoring.outputs.appInsightsName
output logAnalyticsName string = monitoring.outputs.logAnalyticsName

output aiSearchName string = aiSearch.outputs.name
output aiSearchEndpoint string = aiSearch.outputs.endpoint
output aiSearchIndexName string = searchIndexName
output aiSearchProjectConnectionId string = foundry.outputs.aiSearchProjectConnectionId
