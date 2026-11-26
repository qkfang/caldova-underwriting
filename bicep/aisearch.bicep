@description('Azure AI Search service name')
param name string

@description('Azure region for the search service')
param location string

@description('Resource tags')
param tags object = {}

@description('Search service SKU')
param sku string = 'basic'

@description('Replica count')
param replicaCount int = 1

@description('Partition count')
param partitionCount int = 1

// Azure AI Search service backing the uw_knowledge index (Caldova Life's
// underwriting guides, the reinsurance treaty summary, the rules and the case
// files). AAD auth so the Foundry account/project and the backend Web App can
// call it with their system-assigned managed identities.
resource searchService 'Microsoft.Search/searchServices@2024-06-01-preview' = {
  name: name
  location: location
  tags: union(tags, { securityControl: 'Ignore' })
  identity: {
    type: 'SystemAssigned'
  }
  sku: {
    name: sku
  }
  properties: {
    replicaCount: replicaCount
    partitionCount: partitionCount
    hostingMode: 'default'
    publicNetworkAccess: 'enabled'
    semanticSearch: 'standard'
    authOptions: {
      aadOrApiKey: {
        aadAuthFailureMode: 'http401WithBearerChallenge'
      }
    }
  }
}

output id string = searchService.id
output name string = searchService.name
output endpoint string = 'https://${searchService.name}.search.windows.net'
output principalId string = searchService.identity.principalId
