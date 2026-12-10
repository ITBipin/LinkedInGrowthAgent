@description('Azure region for all resources')
param location string = resourceGroup().location

@description('Base prefix for resource names')
param appPrefix string = 'lga-prod'

@secure()
@description('Azure SQL administrator password')
param sqlAdminPassword string

resource appServicePlan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: '${appPrefix}-plan'
  location: location
  sku: {
    name: 'B2'
    tier: 'Basic'
  }
  kind: 'linux'
  properties: {
    reserved: true
  }
}

resource storageAccount 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: replace('${appPrefix}store', '-', '')
  location: location
  sku: { name: 'Standard_LRS' }
  kind: 'StorageV2'
  properties: {
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
  }
}

resource blobContainer 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  name: '${storageAccount.name}/default/linkedin-growth-assets'
  properties: {
    publicAccess: 'None'
  }
}

resource sqlServer 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: '${appPrefix}-sql'
  location: location
  properties: {
    administratorLogin: 'lgaadmin'
    administratorLoginPassword: sqlAdminPassword
    minimalTlsVersion: '1.2'
  }
}

resource sqlDb 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: 'LinkedInGrowthAgentDb'
  location: location
  sku: {
    name: 'Basic'
    tier: 'Basic'
  }
}

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: '${appPrefix}-kv'
  location: location
  properties: {
    sku: { family: 'A', name: 'standard' }
    tenantId: subscription().tenantId
    enableRbacAuthorization: true
  }
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: '${appPrefix}-ai'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
  }
}

resource apiApp 'Microsoft.Web/sites@2023-12-01' = {
  name: '${appPrefix}-api'
  location: location
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: appServicePlan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      alwaysOn: true
      appSettings: [
        { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
        { name: 'AzureKeyVault__VaultUri', value: keyVault.properties.vaultUri }
        { name: 'ApplicationInsights__ConnectionString', value: appInsights.properties.ConnectionString }
      ]
    }
  }
}

resource workerApp 'Microsoft.Web/sites@2023-12-01' = {
  name: '${appPrefix}-worker'
  location: location
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: appServicePlan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      alwaysOn: true
    }
  }
}

output apiUrl string = 'https://${apiApp.properties.defaultHostName}'
output keyVaultUri string = keyVault.properties.vaultUri
