# =============================================================================
# Allt efter 00-start.ps1 i ett svep: databas, funktioner, API och klient.
#
#   ./04-all.ps1
#
# Stannar vid första felet. Kör sedan ./05-simulate.ps1.
# =============================================================================
$ErrorActionPreference = "Stop"

& "$PSScriptRoot\00b-create-db-users.ps1"
& "$PSScriptRoot\01-deploy-functions.ps1"
& "$PSScriptRoot\02-deploy-api.ps1"
& "$PSScriptRoot\03-deploy-client.ps1"

Write-Host ""
Write-Host "Klart. Öppna klienten och kör ./05-simulate.ps1 för att skicka mätvärden." -ForegroundColor Green
