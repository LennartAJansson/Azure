# =============================================================================
# Steg 3 - Starta MessagingApi (publicerar meddelanden till topicen "demo")
#
#   ./02-run-api.ps1           mot emulatorn (lokalt)
#   ./02-run-api.ps1 -Cloud    mot Azure Service Bus (hämtar Send-nyckeln med az)
#
# API:t lyssnar på http://localhost:5080. Anropa det med MessagingApi.http
# (Bruno / VS Code REST Client). Nyckeln sätts bara som miljövariabel i den här
# processen och sparas aldrig i en fil.
# =============================================================================
param([switch]$Cloud)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

if ($Cloud) {
    . "$PSScriptRoot\lab-vars.ps1"
    $conn = az servicebus topic authorization-rule keys list `
        --resource-group $rg --namespace-name $sbNamespace --topic-name $topic `
        --name send --query primaryConnectionString -o tsv
    $conn = $conn -replace ';EntityPath=[^;]*', ''
    Write-Host "Skickar till Azure: $sbFqdn (policy: send)" -ForegroundColor Cyan
}
else {
    $conn = "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;"
    Write-Host "Skickar till emulatorn (localhost)" -ForegroundColor Cyan
}

$env:ServiceBus__Connection = $conn
dotnet run --project "$PSScriptRoot\MessagingApi\MessagingApi.csproj" --urls http://localhost:5080
