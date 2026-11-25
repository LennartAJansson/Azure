// =============================================================================
// Service Bus för kväll 6 - namespace (Standard), topic "build-events" med två
// subscriptions och SAS-policies med minsta möjliga behörighet.
//
//   lamp   - Flasher på Pi:n. Filterregel: bara färdiga bygge (failed/succeeded).
//   audit  - tar emot alla byggen (ingen filterregel), för loggning.
//
//   send      (Send)   på topicen - för Function som publicerar
//   listen    (Listen) på topicen - för Flasher på Pi:n
//   explorer  (Manage) på namespace - för Service Bus Explorer
//
// Standard behövs för topics och har en fast timavgift - riv ned samma kväll.
// Duplicate detection kan bara slås på när topicen skapas.
// =============================================================================
param location string
param namespaceName string
param topicName string = 'build-events'
param tags object = {}

@description('Antal leveransförsök innan meddelandet flyttas till dead-letter.')
param maxDeliveryCount int = 5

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
    duplicateDetectionHistoryTimeWindow: 'PT10M'
    defaultMessageTimeToLive: 'PT1H'
  }
}

resource lamp 'Microsoft.ServiceBus/namespaces/topics/subscriptions@2024-01-01' = {
  parent: topic
  name: 'lamp'
  properties: {
    maxDeliveryCount: maxDeliveryCount
    lockDuration: 'PT30S'
    defaultMessageTimeToLive: 'PT1H'
    deadLetteringOnMessageExpiration: false
  }
}

// En egen regel med eget namn. Skrev vi regeln som $Default blev lamp utan regler efter deployen, och en subscription
// utan regler får inga meddelanden. Kontrollera med: az servicebus topic subscription rule list (se README).
resource lampFilter 'Microsoft.ServiceBus/namespaces/topics/subscriptions/rules@2024-01-01' = {
  parent: lamp
  name: 'build-result'
  properties: {
    filterType: 'SqlFilter'
    sqlFilter: {
      sqlExpression: 'result IN (\'failed\', \'succeeded\')'
    }
  }
}

resource audit 'Microsoft.ServiceBus/namespaces/topics/subscriptions@2024-01-01' = {
  parent: topic
  name: 'audit'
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
output subscriptionName string = lamp.name
