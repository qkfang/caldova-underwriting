@description('App Service Plan name')
param appServicePlanName string

@description('Backend Web App name')
param backendAppName string

@description('Azure region')
param location string

@description('Resource tags')
param tags object = {}

@description('App Service Plan SKU name')
param skuName string = 'S1'

@description('App Service Plan SKU tier')
param skuTier string = 'Standard'

@description('Application Insights connection string')
param appInsightsConnectionString string

@description('Application Insights instrumentation key')
param appInsightsInstrumentationKey string

@description('Linux runtime stack for the backend Web App')
param backendLinuxFxVersion string = 'DOTNETCORE|10.0'

@description('Startup command for the backend Web App')
param backendAppCommandLine string = 'dotnet uw-backend.dll'

@description('Microsoft Foundry project endpoint URL consumed by the backend agent factory')
param projectEndpoint string

@description('Model deployment name (e.g. gpt-5.5)')
param modelDeploymentName string

@description('Tenant ID used by DefaultAzureCredential in the backend')
param tenantId string = tenant().tenantId

@description('Foundry connection ID for the underwriting knowledge Azure AI Search index (optional)')
param searchConnectionId string = ''

@description('Azure AI Search index name for the underwriting knowledge base')
param searchIndexName string = 'uw_knowledge'

resource appServicePlan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: appServicePlanName
  location: location
  tags: tags
  sku: {
    name: skuName
    tier: skuTier
  }
  kind: 'linux'
  properties: {
    reserved: true
  }
}

// The backend hosts the Blazor workbench, the agent APIs and the MCP server
// (/mcp) that the Foundry agents call back into, so APP_MCP_URL is its own
// public host name.
resource backendApp 'Microsoft.Web/sites@2023-12-01' = {
  name: backendAppName
  location: location
  tags: tags
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: appServicePlan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: backendLinuxFxVersion
      appCommandLine: backendAppCommandLine
      alwaysOn: true
      webSocketsEnabled: true
      ftpsState: 'Disabled'
      minTlsVersion: '1.2'
      http20Enabled: true
      appSettings: [
        {
          name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
          value: appInsightsConnectionString
        }
        {
          name: 'APPINSIGHTS_INSTRUMENTATIONKEY'
          value: appInsightsInstrumentationKey
        }
        {
          name: 'ApplicationInsightsAgent_EXTENSION_VERSION'
          value: '~3'
        }
        {
          name: 'WEBSITES_ENABLE_APP_SERVICE_STORAGE'
          value: 'false'
        }
        {
          name: 'ASPNETCORE_ENVIRONMENT'
          value: 'Production'
        }
        {
          name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED'
          value: 'true'
        }
        {
          name: 'AZURE_AI_PROJECT_ENDPOINT'
          value: projectEndpoint
        }
        {
          name: 'AZURE_AI_MODEL_DEPLOYMENT_NAME'
          value: modelDeploymentName
        }
        {
          name: 'AZURE_TENANT_ID'
          value: tenantId
        }
        {
          name: 'AZURE_AI_SEARCH_CONNECTION_ID'
          value: searchConnectionId
        }
        {
          name: 'AZURE_AI_SEARCH_INDEX_NAME'
          value: searchIndexName
        }
        {
          name: 'APP_MCP_URL'
          value: 'https://${backendAppName}.azurewebsites.net'
        }
      ]
    }
  }
}

output appServicePlanId string = appServicePlan.id
output appServicePlanName string = appServicePlan.name
output backendAppName string = backendApp.name
output backendAppHostName string = backendApp.properties.defaultHostName
output backendAppUrl string = 'https://${backendApp.properties.defaultHostName}'
output backendPrincipalId string = backendApp.identity.principalId
