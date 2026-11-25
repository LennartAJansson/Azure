# =============================================================================
# Städa - riv ned allt för kväll 6
#
#   ./99-cleanup.ps1
#
# Tar bort resource group (Service Bus, Function App, lagringskonto). Service Bus
# Standard har en fast timavgift - gör detta direkt efter labben.
# Ta också bort Service Hooken i Azure DevOps, den ligger utanför resource group.
# =============================================================================
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\lab-vars.ps1"

az group delete --name $rg --yes

Write-Host "Borttaget. Kontrollera:" -ForegroundColor Green
az group list -o table
