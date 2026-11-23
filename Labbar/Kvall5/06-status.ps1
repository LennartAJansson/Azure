# =============================================================================
# Steg 7-8 - Status för subscriptionen i Azure (antal meddelanden)
#
#   ./06-status.ps1
#
# Function App på Flex Consumption har ingen logstream och ingen
# Application Insights i den här labben. Det här är sättet att se vad som hänt:
#   active      = väntar på en mottagare
#   deadletter  = gav upp efter MaxDeliveryCount försök
# Efter ett vanligt meddelande och ett poison-meddelande: active 0, deadletter 1.
# =============================================================================
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot\lab-vars.ps1"

$c = az servicebus topic subscription show --resource-group $rg --namespace-name $sbNamespace --topic-name $topic --name $subscription --query countDetails -o json | ConvertFrom-Json

Write-Host "Subscription: $topic/$subscription" -ForegroundColor Cyan
Write-Host ("  active      : {0}" -f $c.activeMessageCount)
Write-Host ("  deadletter  : {0}" -f $c.deadLetterMessageCount)
