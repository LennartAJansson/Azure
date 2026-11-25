# =============================================================================
# Steg 1 - Starta molnmiljön för kväll 6 (Service Bus + Function App)
#
#   ./00-start.ps1
#
# Skapar resource group BuildFeedback och kör main.bicep: Service Bus Standard
# (topic "build-events", subscriptions "lamp" och "audit", SAS-policies send/listen/
# explorer) och en Function App på Flex Consumption med lagringskonto.
# Skriver sedan namnen till lab-vars.ps1 som de andra skripten läser.
#
# OBS: Service Bus Standard har en fast timavgift. Kör ./99-cleanup.ps1 efter kvällen.
# Byt region om Flex Consumption saknas:  ./00-start.ps1 -Location westeurope
# =============================================================================
param(
    [string]$Location = "swedencentral",
    [string]$ResourceGroup = "BuildFeedback"
)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true   # stoppa om ett az-kommando misslyckas

$account = az account show -o json | ConvertFrom-Json
Write-Host "Prenumeration: $($account.name)" -ForegroundColor Cyan

$owner = $env:USERNAME
az group create --name $ResourceGroup --location $Location --tags "owner=$owner" "course=azure-kvallskurs" "kvall=6" -o none

Write-Host "Kör main.bicep (tar några minuter)..." -ForegroundColor Cyan
$out = az deployment group create --resource-group $ResourceGroup --template-file "$PSScriptRoot\main.bicep" --parameters "location=$Location" "owner=$owner" --query properties.outputs -o json | ConvertFrom-Json

# Inga nycklar skrivs hit - de hämtas med az när de behövs.
$vars = @"
`$rg = '$ResourceGroup'
`$location = '$Location'
`$sbNamespace = '$($out.sbNamespace.value)'
`$sbFqdn = '$($out.sbFqdn.value)'
`$topic = '$($out.topicName.value)'
`$subscription = '$($out.subscriptionName.value)'
`$func = '$($out.funcName.value)'
`$funcHost = '$($out.funcHost.value)'
"@
Set-Content -Path "$PSScriptRoot\lab-vars.ps1" -Value $vars -Encoding utf8

Write-Host ""
Write-Host "Klart. Namnen ligger i lab-vars.ps1:" -ForegroundColor Green
Get-Content "$PSScriptRoot\lab-vars.ps1"

Write-Host ""
Write-Host "Nästa: ./01-publish.ps1" -ForegroundColor Yellow
