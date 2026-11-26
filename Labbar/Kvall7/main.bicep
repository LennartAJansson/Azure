// =============================================================================
// Kväll 7 - Ingest, idempotens och realtid. Hela kedjan i en deployment.
//
//   Sensor / simulator --HTTPS--> Function "ingest" --> Service Bus topic "telemetry"
//                                                           |
//   Function "telemetry-consumer" <-------------------------+
//        |--> Azure SQL (idempotent, MERGE på deviceId + seq)
//        '--> SignalR Service --> Angular (Static Web Apps)
//   Angular --HTTPS--> API (App Service) --> Azure SQL (historik, senaste värde)
//
//   az deployment group create -g rg-azure-kvall7 -f main.bicep -p owner=... (osv)
//   (00-start.ps1 gör det åt er och skickar in parametrarna)
//
// Skapar: Azure SQL (endast Entra), App Service (API, Managed Identity),
// Service Bus Standard, Function App på Flex Consumption (Managed Identity),
// SignalR Service (Free, serverless) och Static Web Apps (Free).
//
// Inga hemligheter hamnar här. Service Bus-nycklar, SignalR-nyckel och
// enhetsnycklar sätts som App Settings av 01-deploy-functions.ps1.
// Namnen får ett unikt suffix - SQL-servrar, webbappar, namespace och lagringskonton
// måste ha globalt unika namn.
// =============================================================================
targetScope = 'resourceGroup'

param location string = resourceGroup().location
param owner string

@description('Entra-användarens UPN (az ad signed-in-user show --query userPrincipalName)')
param adminLogin string
@description('Entra-användarens objectId (az ad signed-in-user show --query id)')
param adminObjectId string
@description('Din publika IP för SQL-brandväggen')
param clientIp string
param useFreeOffer bool = false
@description('Static Web Apps Free finns inte i alla regioner (swedencentral saknas).')
param swaLocation string = 'westeurope'
@description('SignalR Service. Byt om regionen saknar Free-nivån.')
param signalrLocation string = location

var suffix = uniqueString(resourceGroup().id)
var tags = {
  owner: owner
  course: 'azure-kvallskurs'
  kvall: '7'
}

var sqlName = 'sql-azkurs-${suffix}'
var dbName = 'telemetry'
var appName = 'app-azkurs-${suffix}'
var swaName = 'swa-azkurs-${suffix}'
var sbName = 'sb-azkurs-${suffix}'
var funcName = 'func-azkurs-${suffix}'
var signalrName = 'sigr-azkurs-${suffix}'

// Samma anslutning för API:t och funktionerna: ingen användare, inget lösenord - identiteten avgör.
// Connection Timeout och ConnectRetry låter en pausad serverless-databas hinna vakna.
var sqlConnection = 'Server=tcp:${sql.outputs.fqdn},1433;Database=${dbName};Authentication=Active Directory Default;Encrypt=True;Connection Timeout=60;ConnectRetryCount=5;ConnectRetryInterval=10;'

module sql './modules/sql.bicep' = {
  name: 'sql'
  params: {
    location: location
    serverName: sqlName
    dbName: dbName
    tags: tags
    adminLogin: adminLogin
    adminObjectId: adminObjectId
    clientIp: clientIp
    useFreeOffer: useFreeOffer
  }
}

module swa './modules/staticwebapp.bicep' = {
  name: 'swa'
  params: {
    location: swaLocation
    name: swaName
    tags: tags
  }
}

module sb './modules/servicebus.bicep' = {
  name: 'servicebus'
  params: {
    location: location
    namespaceName: sbName
    tags: tags
  }
}

module signalr './modules/signalr.bicep' = {
  name: 'signalr'
  params: {
    location: signalrLocation
    name: signalrName
    tags: tags
    corsOrigins: [
      'https://${swa.outputs.hostname}'
      'http://localhost:4200'
    ]
  }
}

module func './modules/functionapp.bicep' = {
  name: 'functionapp'
  params: {
    location: location
    functionAppName: funcName
    planName: 'plan-azkurs-func'
    storageName: 'stazkurs${suffix}'
    tags: tags
    // Negotiate anropas från webbläsaren (Angular). http://localhost:4200 läggs till för ng serve.
    corsOrigins: [
      'https://${swa.outputs.hostname}'
      'http://localhost:4200'
    ]
    extraAppSettings: [
      {
        name: 'ConnectionStrings__TelemetryDb'
        value: sqlConnection
      }
      {
        name: 'TelemetryTopic'
        value: sb.outputs.topicName
      }
    ]
  }
}

module app './modules/appservice.bicep' = {
  name: 'app'
  params: {
    location: location
    planName: 'plan-azkurs'
    appName: appName
    tags: tags
    // CORS: bara den egna klienten, plus ng serve lokalt.
    corsOrigins: [
      'https://${swa.outputs.hostname}'
      'http://localhost:4200'
    ]
    appSettings: [
      {
        name: 'ConnectionStrings__TelemetryDb'
        value: sqlConnection
      }
      {
        name: 'OpenApi__Enabled'
        value: 'true'
      }
    ]
  }
}

output appName string = app.outputs.appName
output appHost string = app.outputs.defaultHostName
output appPrincipalId string = app.outputs.principalId
output sqlServer string = sql.outputs.serverName
output sqlFqdn string = sql.outputs.fqdn
output dbName string = sql.outputs.dbName
output sbNamespace string = sb.outputs.namespaceName
output sbFqdn string = sb.outputs.fqdn
output topicName string = sb.outputs.topicName
output subscriptionName string = sb.outputs.subscriptionName
output funcName string = func.outputs.functionAppName
output funcHost string = func.outputs.functionAppHost
output funcPrincipalId string = func.outputs.principalId
output signalrName string = signalr.outputs.name
output signalrHost string = signalr.outputs.hostName
output swaName string = swa.outputs.name
output swaHost string = swa.outputs.hostname
