# =============================================================================
# Steg 3 - Deploya funktionerna (ingest, telemetry-consumer, negotiate)
#
#   ./01-deploy-functions.ps1
#
# 1. Hämtar nycklarna från Azure och sätter dem som App Settings (aldrig i en fil):
#      ServiceBusSendConnection  <- policy "send"   (ingest skickar)
#      ServiceBusConnection      <- policy "listen" (consumer lyssnar)
#      AzureSignalRConnectionString <- SignalR Service (negotiate + utskick)
#      DeviceKeys                <- en slumpad enhetsnyckel, skapas första gången
# 2. Bygger och publicerar projektet TelemetryFunctions med Core Tools.
#
# Enhetsnyckeln hämtas senare av 05-simulate.ps1 direkt från Azure. Till ESP32:n
# visas den med:  ./01-deploy-functions.ps1 -ShowDeviceKey
# =============================================================================
param([switch]$ShowDeviceKey)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot\lab-vars.ps1"

function Get-AppSetting([string]$name) {
    az functionapp config appsettings list --resource-group $rg --name $func --query "[?name=='$name'].value | [0]" -o tsv
}

if ($ShowDeviceKey) {
    Write-Host "INGEST_URL=$ingestUrl"
    Write-Host "DEVICE_KEY=$(Get-AppSetting 'DeviceKeys')"
    return
}

if (-not (Get-Command func -ErrorAction SilentlyContinue)) {
    throw "Azure Functions Core Tools saknas. Installera: winget install Microsoft.Azure.FunctionsCoreTools"
}

# Service Bus: en nyckel per behörighet. ";EntityPath=..." tas bort - vi väljer topic i koden.
$send = (az servicebus topic authorization-rule keys list --resource-group $rg --namespace-name $sbNamespace --topic-name $topic --name send --query primaryConnectionString -o tsv) -replace ';EntityPath=[^;]*', ''
$listen = (az servicebus topic authorization-rule keys list --resource-group $rg --namespace-name $sbNamespace --topic-name $topic --name listen --query primaryConnectionString -o tsv) -replace ';EntityPath=[^;]*', ''
$signalrConn = az signalr key list --resource-group $rg --name $signalr --query primaryConnectionString -o tsv

# Enhetsnyckeln: behåll en befintlig så att redan inställda sensorer fortsätter fungera vid omdeploy.
$deviceKeys = Get-AppSetting 'DeviceKeys'
if (-not $deviceKeys) {
    $bytes = New-Object byte[] 24
    [Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
    $deviceKeys = [Convert]::ToBase64String($bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=')
    Write-Host "Ny enhetsnyckel skapad." -ForegroundColor Cyan
}

az functionapp config appsettings set --resource-group $rg --name $func --settings `
    "ServiceBusSendConnection=$send" `
    "ServiceBusConnection=$listen" `
    "AzureSignalRConnectionString=$signalrConn" `
    "DeviceKeys=$deviceKeys" -o none
Write-Host "App Settings satta (send, listen, SignalR, DeviceKeys)." -ForegroundColor Green

Push-Location "$PSScriptRoot\TelemetryFunctions"
# --dotnet-isolated: Core Tools hittar annars inte språket (det finns ingen local.settings.json i repot).
try { func azure functionapp publish $func --dotnet-isolated }
finally { Pop-Location }

Write-Host ""
Write-Host "Ingest:    POST $ingestUrl   (header x-device-key)" -ForegroundColor Green
Write-Host "Negotiate: POST https://$funcHost/api/negotiate" -ForegroundColor Green
Write-Host "Visa enhetsnyckeln för ESP32:  ./01-deploy-functions.ps1 -ShowDeviceKey" -ForegroundColor Yellow
