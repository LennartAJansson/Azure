// =============================================================================
// Azure SignalR Service i serverless-läge (Free).
//
// Serverless betyder att tjänsten håller webbläsarnas anslutningar och att
// Functions skickar meddelanden till den (output binding). Det finns ingen
// SignalR-server som vi driftar själva.
//
//   Angular --negotiate--> Function  (får url + token)
//   Angular <==WebSocket==> SignalR Service <--REST-- Function (consumer)
//
// Free_F1: 20 samtidiga anslutningar och 20 000 meddelanden per dygn. Det räcker
// gott för labben, men en enda sensor var tionde sekund ger redan 8 640 per dygn.
// Nyckeln (connection string) hämtas av 01-deploy-functions.ps1, inte härifrån.
// =============================================================================
param location string
param name string
param tags object = {}

@description('Origins som får ansluta från webbläsaren, t.ex. https://<swa-hostname> och http://localhost:4200.')
param corsOrigins array = []

@allowed([
  'Free_F1'
  'Standard_S1'
])
param skuName string = 'Free_F1'

resource signalr 'Microsoft.SignalRService/signalR@2024-03-01' = {
  name: name
  location: location
  tags: tags
  sku: {
    name: skuName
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
    cors: {
      allowedOrigins: corsOrigins
    }
    tls: {
      clientCertEnabled: false
    }
  }
}

output name string = signalr.name
output hostName string = signalr.properties.hostName
