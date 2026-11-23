# =============================================================================
# Städa - riv ned allt för kväll 5
#
#   ./99-cleanup.ps1
#
# Tar bort resource group (Service Bus, Function App, lagringskonto) och stoppar
# emulatorn. Service Bus Standard har en fast timavgift - gör detta direkt efter
# labben.
# =============================================================================
$ErrorActionPreference = "Stop"
. "$PSScriptRoot\lab-vars.ps1"

az group delete --name $rg --yes

Set-Location $PSScriptRoot
if (Get-Command docker -ErrorAction SilentlyContinue) {
    docker compose down -v
}

Write-Host "Borttaget. Kontrollera:" -ForegroundColor Green
az group list -o table
