// =============================================================================
// Service Bus - namespace (Standard), topic med duplicate detection, en
// subscription och SAS-policies med minsta möjliga behörighet.
//
//   send      (Send)   på topicen - för API:t som publicerar
//   listen    (Listen) på topicen - för Functionen som konsumerar
//   explorer  (Manage) på namespace - för Service Bus Explorer
//
// Standard behövs för topics och har en fast timavgift - riv ned samma kväll.
// Duplicate detection kan bara slås på när topicen skapas.
// =============================================================================
param location string
param namespaceName string
param topicName string = 'demo'
param subscriptionName string = 'consumer'
param tags object = {}

@description('Antal leveransförsök innan meddelandet flyttas till dead-letter. Lågt värde gör labben snabb.')
param maxDeliveryCount int = 3

resource ns 'Microsoft.ServiceBus/namespaces@2024-01-01' = {
  name: namespaceName
  location: location
  tags: tags
  sku: {
    name: 'Standard'
    tier: 'Standard'
  }
  properties: {
    minimumTlsVersion: '1.2'
    disableLocalAuth: false // SAS är på (kvällens beslut). Sätt true när ni går över till identitet.
  }
}

resource topic 'Microsoft.ServiceBus/namespaces/topics@2024-01-01' = {
  parent: ns
  name: topicName
  properties: {
    requiresDuplicateDetection: true
    duplicateDetectionHistoryTimeWindow: 'PT5M'
    defaultMessageTimeToLive: 'PT1H'
  }
}

resource sub 'Microsoft.ServiceBus/namespaces/topics/subscriptions@2024-01-01' = {
  parent: topic
  name: subscriptionName
  properties: {
    maxDeliveryCount: maxDeliveryCount
    lockDuration: 'PT30S'
    defaultMessageTimeToLive: 'PT1H'
    deadLetteringOnMessageExpiration: false
  }
}

resource sendRule 'Microsoft.ServiceBus/namespaces/topics/authorizationRules@2024-01-01' = {
  parent: topic
  name: 'send'
  properties: {
    rights: [
      'Send'
    ]
  }
}

resource listenRule 'Microsoft.ServiceBus/namespaces/topics/authorizationRules@2024-01-01' = {
  parent: topic
  name: 'listen'
  properties: {
    rights: [
      'Listen'
    ]
  }
}

resource explorerRule 'Microsoft.ServiceBus/namespaces/authorizationRules@2024-01-01' = {
  parent: ns
  name: 'explorer'
  properties: {
    rights: [
      'Listen'
      'Send'
      'Manage'
    ]
  }
}

output namespaceName string = ns.name
output fqdn string = '${ns.name}.servicebus.windows.net'
output topicName string = topic.name
output subscriptionName string = sub.name
