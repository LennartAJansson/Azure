# =============================================================================
# Städa - riv ned allt för kväll 7
#
#   ./99-cleanup.ps1
#
# Tar bort resource group (SQL, App Service, Service Bus, Function App, SignalR,
# Static Web Apps, lagringskonto). Service Bus Standard har en fast timavgift -
# gör detta direkt efter labben.
# =============================================================================
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\lab-vars.ps1"

az group delete --name $rg --yes

foreach ($f in "lab-vars.ps1", "api.zip") {
    if (Test-Path "$PSScriptRoot\$f") { Remove-Item "$PSScriptRoot\$f" -Force }
}
if (Test-Path "$PSScriptRoot\publish-api") { Remove-Item "$PSScriptRoot\publish-api" -Recurse -Force }

Write-Host "Borttaget. Kontrollera:" -ForegroundColor Green
az group list -o table
