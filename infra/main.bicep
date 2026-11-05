// FocusPoints: zasoby produkcyjne w darmowych limitach Azure.
// Wdrożenie opisuje infra/README.md.

@description('Region wszystkich zasobów. Flex Consumption nie jest dostępny w każdym regionie.')
param location string = resourceGroup().location

@description('Publiczne ID rozszerzenia Chrome (Plan 2, krok 0.3). Puste = brak reguły CORS.')
param chromeExtensionId string = ''

@description('Authority Entra External ID, np. https://<tenant>.ciamlogin.com/<tenant-id>/v2.0')
param entraAuthority string

@description('Application (client) ID aplikacji FocusPoints-Api.')
param entraAudience string

@allowed(['HeuristicLocal', 'OpenAiCompatible'])
param aiEstimatorProvider string = 'HeuristicLocal'
param aiEstimatorEndpoint string = ''
param aiEstimatorModel string = ''

@description('Na subskrypcję przysługuje tylko jedno konto Cosmos DB Free Tier.')
param enableCosmosFreeTier bool = true

var suffix = uniqueString(resourceGroup().id)
var aiApiKeySecretName = 'ai-estimator-api-key'
var deploymentContainerName = 'deployments'

var cosmosDataContributorRoleId = '00000000-0000-0000-0000-000000000002'
var storageBlobDataOwnerRoleId = 'b7e6dc6d-f1e8-4753-8033-0f276bb0955b'
var keyVaultSecretsUserRoleId = '4633458b-17de-408a-b874-0445c86b69e6'

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-focuspoints-${suffix}'
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

resource insights 'Microsoft.Insights/components@2020-02-02' = {
  name: 'appi-focuspoints-${suffix}'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logs.id
  }
}

resource cosmos 'Microsoft.DocumentDB/databaseAccounts@2024-11-15' = {
  name: 'cosmos-focuspoints-${suffix}'
  location: location
  kind: 'GlobalDocumentDB'
  properties: {
    databaseAccountOfferType: 'Standard'
    enableFreeTier: enableCosmosFreeTier
    disableLocalAuth: true
    consistencyPolicy: { defaultConsistencyLevel: 'Session' }
    locations: [
      {
        locationName: location
        failoverPriority: 0
      }
    ]
  }
}

resource cosmosDatabase 'Microsoft.DocumentDB/databaseAccounts/sqlDatabases@2024-11-15' = {
  parent: cosmos
  name: 'FocusPointsDb'
  properties: {
    resource: { id: 'FocusPointsDb' }
    options: { throughput: 1000 }
  }
}

resource cosmosContainer 'Microsoft.DocumentDB/databaseAccounts/sqlDatabases/containers@2024-11-15' = {
  parent: cosmosDatabase
  name: 'UsersData'
  properties: {
    resource: {
      id: 'UsersData'
      partitionKey: {
        paths: ['/userId']
        kind: 'Hash'
      }
      defaultTtl: -1
    }
  }
}

resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: 'stfp${suffix}'
  location: location
  kind: 'StorageV2'
  sku: { name: 'Standard_LRS' }
  properties: {
    minimumTlsVersion: 'TLS1_2'
    allowBlobPublicAccess: false
    allowSharedKeyAccess: false
  }
}

resource blobService 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: storage
  name: 'default'
}

resource deploymentContainer 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobService
  name: deploymentContainerName
}

resource signalR 'Microsoft.SignalRService/signalR@2024-03-01' = {
  name: 'sigr-focuspoints-${suffix}'
  location: location
  sku: {
    name: 'Free_F1'
    tier: 'Free'
    capacity: 1
  }
  kind: 'SignalR'
  properties: {
    features: [
      {
        flag: 'ServiceMode'
        value: 'Serverless'
      }
    ]
    cors: { allowedOrigins: ['*'] }
  }
}

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: take('kv-fp-${suffix}', 24)
  location: location
  properties: {
    tenantId: subscription().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: true
  }
}

// Plan Flex Consumption: Linux Consumption nie obsługuje .NET 10.
resource plan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: 'plan-focuspoints-${suffix}'
  location: location
  kind: 'functionapp'
  sku: {
    name: 'FC1'
    tier: 'FlexConsumption'
  }
  properties: { reserved: true }
}

resource functionApp 'Microsoft.Web/sites@2024-04-01' = {
  name: 'func-focuspoints-${suffix}'
  location: location
  kind: 'functionapp,linux'
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    functionAppConfig: {
      deployment: {
        storage: {
          type: 'blobContainer'
          value: '${storage.properties.primaryEndpoints.blob}${deploymentContainerName}'
          authentication: { type: 'SystemAssignedIdentity' }
        }
      }
      scaleAndConcurrency: {
        maximumInstanceCount: 40
        instanceMemoryMB: 2048
      }
      runtime: {
        name: 'dotnet-isolated'
        version: '10.0'
      }
    }
    siteConfig: {
      cors: {
        allowedOrigins: empty(chromeExtensionId) ? [] : ['chrome-extension://${chromeExtensionId}']
      }
      // Na Linuksie separatorem sekcji konfiguracji jest "__", nie ":".
      appSettings: [
        { name: 'AzureWebJobsStorage__accountName', value: storage.name }
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: insights.properties.ConnectionString }
        { name: 'Storage__Provider', value: 'Cosmos' }
        { name: 'Cosmos__AccountEndpoint', value: cosmos.properties.documentEndpoint }
        { name: 'Cosmos__AutoCreateDatabase', value: 'false' }
        { name: 'Auth__Mode', value: 'EntraId' }
        { name: 'Auth__EntraAuthority', value: entraAuthority }
        { name: 'Auth__EntraAudience', value: entraAudience }
        { name: 'AiEstimator__Provider', value: aiEstimatorProvider }
        { name: 'AiEstimator__Endpoint', value: aiEstimatorEndpoint }
        { name: 'AiEstimator__Model', value: aiEstimatorModel }
        { name: 'AiEstimator__ApiKey', value: '@Microsoft.KeyVault(VaultName=${keyVault.name};SecretName=${aiApiKeySecretName})' }
        { name: 'SignalR__ConnectionString', value: signalR.listKeys().primaryConnectionString }
      ]
    }
  }
  dependsOn: [deploymentContainer]
}

resource functionStorageRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: storage
  name: guid(storage.id, functionApp.id, storageBlobDataOwnerRoleId)
  properties: {
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageBlobDataOwnerRoleId)
  }
}

resource functionKeyVaultRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: keyVault
  name: guid(keyVault.id, functionApp.id, keyVaultSecretsUserRoleId)
  properties: {
    principalId: functionApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUserRoleId)
  }
}

resource functionCosmosRole 'Microsoft.DocumentDB/databaseAccounts/sqlRoleAssignments@2024-11-15' = {
  parent: cosmos
  name: guid(cosmos.id, functionApp.id, cosmosDataContributorRoleId)
  properties: {
    principalId: functionApp.identity.principalId
    roleDefinitionId: '${cosmos.id}/sqlRoleDefinitions/${cosmosDataContributorRoleId}'
    scope: cosmos.id
  }
}

output functionAppName string = functionApp.name
output functionAppUrl string = 'https://${functionApp.properties.defaultHostName}/api'
output keyVaultName string = keyVault.name
output aiApiKeySecretName string = aiApiKeySecretName
