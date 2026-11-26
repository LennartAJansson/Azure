// =============================================================================
// Service Bus för kväll 7 - namespace (Standard), topic "telemetry" med
// duplicate detection, en subscription och SAS-policies med minsta möjliga
// behörighet. Samma uppbyggnad som kväll 5 och 6.
//
//   send      (Send)   på topicen - för ingest-funktionen som publicerar
//   listen    (Listen) på topicen - för consumer-funktionen
//   explorer  (Manage) på namespace - för Service Bus Explorer
//
// Duplicate detection är ett första skydd mot dubbletter (MessageId =
// "{deviceId}:{seq}"), men det gäller bara inom tidsfönstret. Det riktiga skyddet
// är den unika nyckeln i databasen (se KONTRAKT.md avsnitt 2).
//
// Standard behövs för topics och har en fast timavgift - riv ned samma kväll.
// Duplicate detection kan bara slås på när topicen skapas.
// =============================================================================
param location string
param namespaceName string
param topicName string = 'telemetry'
param subscriptionName string = 'consumer'
param tags object = {}

@description('Antal leveransförsök innan meddelandet flyttas till dead-letter.')
param maxDeliveryCount int = 5

@description('Fönster för duplicate detection. Molnet tillåter upp till sju dygn, emulatorn bara fem minuter.')
param duplicateDetectionWindow string = 'PT10M'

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
    disableLocalAuth: false // SAS är på (kursens beslut sedan kväll 5). Identitet är nästa steg (kväll 8).
  }
}

resource topic 'Microsoft.ServiceBus/namespaces/topics@2024-01-01' = {
  parent: ns
  name: topicName
  properties: {
    requiresDuplicateDetection: true
    duplicateDetectionHistoryTimeWindow: duplicateDetectionWindow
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
