using 'main.bicep'

param baseName = 'caldovauw'
param location = 'eastus2'
param appServiceLocation = 'westus3'
param searchLocation = 'westus2'
param modelName = 'gpt-5.5'
param modelVersion = '2026-04-24'
param modelSkuName = 'DataZoneStandard'
param modelCapacity = 600
param principals = [
  {
    id: '4b74544b-02c6-4e4f-b936-732c9c3fff65'
    principalType: 'User'
  }
]
