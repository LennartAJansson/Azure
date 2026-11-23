// =============================================================================
// Kväll 5 - Service Bus och Functions
//
//   az deployment group create -g rg-azure-kvall5 -f main.bicep -p owner=<namn>
//   (00-start.ps1 gör det åt er)
//
// Skapar: Service Bus (Standard) med topic "demo", subscription "consumer" och
// SAS-policies, samt en Function App (Flex Consumption) med lagringskonto.
// Namnen får ett unikt suffix - namespace, lagringskonto och Function App måste
// ha globalt unika namn.
// =============================================================================
targetScope = 'resourceGroup'

param location string = resourceGroup().location
param owner string

var suffix = uniqueString(resourceGroup().id)
var tags = {
  owner: owner
  course: 'azure-kvallskurs'
  kvall: '5'
}

module sb './modules/servicebus.bicep' = {
  name: 'servicebus'
  params: {
    location: location
    namespaceName: 'sb-azkurs-${suffix}'
    tags: tags
  }
}

module func './modules/functionapp.bicep' = {
  name: 'functionapp'
  params: {
    location: location
    functionAppName: 'func-azkurs-${suffix}'
    planName: 'plan-azkurs-func'
    storageName: 'stazkurs${suffix}'
    tags: tags
  }
}

output sbNamespace string = sb.outputs.namespaceName
output sbFqdn string = sb.outputs.fqdn
output topicName string = sb.outputs.topicName
output subscriptionName string = sb.outputs.subscriptionName
output funcName string = func.outputs.functionAppName
output funcHost string = func.outputs.functionAppHost
