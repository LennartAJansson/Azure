// =============================================================================
// Kväll 6 - Byggfeedback: Service Bus (topic build-events) och Function App
//
//   az deployment group create -g BuildFeedback -f main.bicep -p owner=<namn>
//   (00-start.ps1 gör det åt er)
//
// Moduler: servicebus.bicep (topic, subscriptions lamp och audit, SAS-policies)
// och functionapp.bicep (Flex Consumption, samma modul som kväll 5).
// Namnen får ett unikt suffix, eftersom namespace, lagringskonto och Function App
// måste ha globalt unika namn.
// =============================================================================
targetScope = 'resourceGroup'

param location string = resourceGroup().location
param owner string

var suffix = uniqueString(resourceGroup().id)
var tags = {
  owner: owner
  course: 'azure-kvallskurs'
  kvall: '6'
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
