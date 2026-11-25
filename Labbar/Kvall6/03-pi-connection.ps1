# =============================================================================
# Steg 5 - Connection string för Raspberry Pi:n (Listen)
#
#   ./03-pi-connection.ps1
#
# Lägger raderna för /etc/flasher.env i urklipp. Pi:n får bara Listen-rättighet
# på topicen och läser subscriptionen "lamp".
# =============================================================================
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot\lab-vars.ps1"

$conn = az servicebus topic authorization-rule keys list --resource-group $rg --namespace-name $sbNamespace --topic-name $topic --name listen --query primaryConnectionString -o tsv
$conn = $conn -replace ';EntityPath=[^;]*', ''

@(
    "ServiceBus__ConnectionString=$conn"
    "ServiceBus__Topic=$topic"
    "ServiceBus__Subscription=$subscription"
) -join "`n" | Set-Clipboard

Write-Host "Tre rader för /etc/flasher.env ligger i urklipp (ConnectionString, Topic, Subscription)." -ForegroundColor Green
