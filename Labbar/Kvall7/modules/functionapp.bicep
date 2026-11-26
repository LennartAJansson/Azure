// =============================================================================
// Function App på Flex Consumption (Linux, .NET isolated) + lagringskonto.
// Flex är Microsofts rekommenderade serverlösa plan (Linux Consumption pensioneras).
//
// Kväll 7: samma modul som kväll 5/6 med tre tillägg:
//   - systemtilldelad Managed Identity (för inloggning mot Azure SQL utan lösenord)
//   - corsOrigins (Angular-klienten anropar negotiate-funktionen från webbläsaren)
//   - extraAppSettings (icke-hemliga inställningar, t.ex. connection string UTAN lösenord)
//
// Hemligheter (Service Bus-nycklar, SignalR-nyckel, enhetsnycklar) sätts INTE här.
// De hämtas av 01-deploy-functions.ps1 och blir App Settings, så att nycklarna
// aldrig hamnar i Bicep-filer eller deployment-historik.
// =============================================================================
param location string
param functionAppName string
param planName string
param storageName string
param tags object = {}

@description('Kontrollera att Flex Consumption och runtime finns i regionen innan kvällen.')
param runtimeVersion string = '10.0'

param instanceMemoryMB int = 2048
param maximumInstanceCount int = 10

@description('Origins som får anropa funktionerna från webbläsaren (CORS), t.ex. https://<swa-hostname>.')
param corsOrigins array = []

@description('Lista med { name, value } som läggs till bland App Settings. Inga hemligheter.')
param extraAppSettings array = []

var deploymentContainer = 'app-package'
var storageConn = 'DefaultEndpointsProtocol=https;AccountName=${storage.name};EndpointSuffix=${environment().suffixes.storage};AccountKey=${storage.listKeys().keys[0].value}'

resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: storageName
  location: location
  tags: tags
  kind: 'StorageV2'
  sku: {
    name: 'Standard_LRS'
  }
  properties: {
    minimumTlsVersion: 'TLS1_2'
    allowBlobPublicAccess: false
    supportsHttpsTrafficOnly: true
  }
}

resource blobService 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: storage
  name: 'default'
}

resource container 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobService
  name: deploymentContainer
  properties: {
    publicAccess: 'None'
  }
}

resource plan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: planName
  location: location
  tags: tags
  kind: 'functionapp'
  sku: {
    tier: 'FlexConsumption'
    name: 'FC1'
  }
  properties: {
    reserved: true // Linux
  }
}

resource functionApp 'Microsoft.Web/sites@2024-04-01' = {
  name: functionAppName
  location: location
  tags: tags
  kind: 'functionapp,linux'
  // Systemtilldelad identitet: skapas och tas bort tillsammans med appen.
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    functionAppConfig: {
      deployment: {
        storage: {
          type: 'blobContainer'
          value: '${storage.properties.primaryEndpoints.blob}${deploymentContainer}'
          authentication: {
            type: 'StorageAccountConnectionString'
            storageAccountConnectionStringName: 'DEPLOYMENT_STORAGE_CONNECTION_STRING'
          }
        }
      }
      scaleAndConcurrency: {
        maximumInstanceCount: maximumInstanceCount
        instanceMemoryMB: instanceMemoryMB
      }
      runtime: {
        name: 'dotnet-isolated'
        version: runtimeVersion
      }
    }
    siteConfig: {
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
      cors: {
        allowedOrigins: corsOrigins
        supportCredentials: false
      }
      appSettings: concat([
        {
          name: 'AzureWebJobsStorage'
          value: storageConn
        }
        {
          name: 'DEPLOYMENT_STORAGE_CONNECTION_STRING'
          value: storageConn
        }
      ], extraAppSettings)
    }
  }
  dependsOn: [
    container
  ]
}

output functionAppName string = functionApp.name
output functionAppHost string = functionApp.properties.defaultHostName
output principalId string = functionApp.identity.principalId
