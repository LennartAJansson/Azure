# =============================================================================
# Steg 7 - Deploya Functionen till Azure och koppla den till Service Bus
#
#   ./04-deploy-function.ps1
#
# 1. Hämtar Listen-nyckeln (SAS) för topicen och sätter den som App Setting
#    "ServiceBusConnection" - triggern pekar på inställningens namn.
# 2. Publicerar Functionen med Core Tools.
# Nyckeln sparas aldrig i en fil.
# =============================================================================
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot\lab-vars.ps1"

if (-not (Get-Command func -ErrorAction SilentlyContinue)) {
    throw "Azure Functions Core Tools saknas. Installera: winget install Microsoft.Azure.FunctionsCoreTools"
}

$conn = az servicebus topic authorization-rule keys list `
    --resource-group $rg --namespace-name $sbNamespace --topic-name $topic `
    --name listen --query primaryConnectionString -o tsv
$conn = $conn -replace ';EntityPath=[^;]*', ''

az functionapp config appsettings set --resource-group $rg --name $func --settings "ServiceBusConnection=$conn" -o none
Write-Host "App Setting ServiceBusConnection satt (policy: listen)." -ForegroundColor Green

Set-Location "$PSScriptRoot\MessageFunctions"
func azure functionapp publish $func

Write-Host ""
Write-Host "Följ loggen:  az webapp log tail --resource-group $rg --name $func" -ForegroundColor Yellow
Write-Host "Eller i portalen: Function App -> consumer -> Monitor / Log stream" -ForegroundColor Yellow
