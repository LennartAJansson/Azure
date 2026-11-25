# =============================================================================
# Steg 3 - URL och nyckel till Service Hooken i Azure DevOps
#
#   ./02a-servicehook-manuell.ps1
#
# Skriver ut URL:en och lägger function-nyckeln i urklipp.
# Azure DevOps: Project settings > Service hooks > Create subscription >
# Web Hooks > Build completed. Lägg nyckeln som HTTP header x-functions-key.
# =============================================================================
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot\lab-vars.ps1"

$key = az functionapp keys list --resource-group $rg --name $func --query functionKeys.default -o tsv
$key | Set-Clipboard

Write-Host "URL:    https://$funcHost/api/build-events"
Write-Host "Header: x-functions-key: <nyckeln ligger i urklipp>"
